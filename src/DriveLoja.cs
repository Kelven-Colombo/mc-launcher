using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;

namespace MCLauncher
{
    /// <summary>
    /// Pasta ou arquivo do Drive da loja, criado pelo MC Hub (anexos das pendências):
    /// "mchub://drive/&lt;id no Drive&gt;/MC%20Hub%5CPend%C3%AAncias%5C…". O caminho é dentro do Meu Drive e só vale
    /// dentro da pasta "MC Hub". Sem o Drive da loja neste PC (ou se o arquivo ainda não chegou), abre no navegador.
    /// </summary>
    public static class DriveLoja
    {
        const string Prefixo = "mchub://drive/";

        public static bool EhPedido(string[] args) => args.Length == 1 && args[0].StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase);

        /// <summary>id e caminho conferidos; null se o link não serve.</summary>
        public static Tuple<string, string> Pedido(string[] args)
        {
            if (!EhPedido(args)) return null;
            var resto = args[0].Substring(Prefixo.Length).TrimEnd('/');
            var barra = resto.IndexOf('/');
            if (barra <= 0) return null;
            string id, caminho;
            try
            {
                id = Uri.UnescapeDataString(resto.Substring(0, barra));
                caminho = Uri.UnescapeDataString(resto.Substring(barra + 1));
            }
            catch { return null; }
            if (!Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{10,128}\z")) return null;
            caminho = Conferir(caminho);
            return caminho == null ? null : Tuple.Create(id, caminho);
        }

        /// <summary>"MC Hub\…", sem "..", sem unidade e sem caracteres que o Windows não aceita.</summary>
        public static string Conferir(string caminho)
        {
            var c = (caminho ?? "").Trim();
            if (c.Length == 0 || c.Length > 400) return null;
            if (!c.StartsWith("MC Hub\\", StringComparison.Ordinal)) return null;
            if (c.IndexOfAny(new[] { '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0 || c.Any(ch => ch < ' ')) return null;
            if (c.Split('\\').Any(p => p.Length == 0 || p == "." || p == "..")) return null;
            return c;
        }

        public static void Abrir(string id, string caminho)
        {
            var web = "https://drive.google.com/open?id=" + Uri.EscapeDataString(id);
            var raiz = Sites.PastaDoDrive();
            if (raiz == null) { Sites.AbrirComContaDaLoja(web); return; }
            var completo = Path.Combine(raiz, caminho);
            // Anexo que acabou de ser enviado: o Drive do PC pode levar alguns segundos para baixar
            for (var i = 0; i < 20 && !Directory.Exists(completo) && !File.Exists(completo); i++) Thread.Sleep(500);
            if (Directory.Exists(completo)) { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + completo + "\"") { UseShellExecute = true }); return; }
            if (File.Exists(completo)) { Process.Start(new ProcessStartInfo(completo) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(completo) ?? "" }); return; }
            MessageBox.Show("Ainda não chegou no Drive deste computador (pode levar alguns minutos):\n\n" + caminho + "\n\nVou abrir no navegador.", "MC Launcher", MessageBoxButton.OK, MessageBoxImage.Information);
            Sites.AbrirComContaDaLoja(web);
        }
    }
}
