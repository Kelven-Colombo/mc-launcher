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
    /// Pasta ou arquivo do Drive da loja, vindo do MC Hub (anexos das pendências). Dois tipos de link:
    ///   "mchub://drive/&lt;id&gt;/&lt;caminho&gt;"  abre a pasta (ou o arquivo) no Explorador;
    ///   "mchub://local/&lt;id&gt;/&lt;caminho&gt;"  mostra o arquivo selecionado na pasta dele (botão de pasta do anexo).
    /// O caminho é dentro do Meu Drive ("MC Hub\Pendências\…" ou qualquer outra pasta), sem "..". Sem o Drive da loja
    /// neste PC (ou se ainda não chegou), abre no navegador pelo id.
    /// </summary>
    public static class DriveLoja
    {
        static readonly string[] Prefixos = { "mchub://drive/", "mchub://local/" };
        /// <summary>Arquivos do Google (Docs, Planilhas…) aparecem no Drive do PC com estas terminações.</summary>
        static readonly string[] DoGoogle = { ".gdoc", ".gsheet", ".gslides", ".gdraw", ".gform", ".gsite", ".gmap", ".gjam", ".glink" };

        public class Pedido
        {
            public string Id;
            public string Caminho;
            /// <summary>Mostrar o arquivo selecionado na pasta (em vez de abrir)</summary>
            public bool Mostrar;
        }

        public static bool EhPedido(string[] args) => args.Length == 1 && Prefixos.Any(p => args[0].StartsWith(p, StringComparison.OrdinalIgnoreCase));

        /// <summary>id e caminho conferidos; null se o link não serve.</summary>
        public static Pedido Ler(string[] args)
        {
            if (!EhPedido(args)) return null;
            var mostrar = args[0].StartsWith(Prefixos[1], StringComparison.OrdinalIgnoreCase);
            var resto = args[0].Substring(Prefixos[0].Length).TrimEnd('/');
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
            return caminho == null ? null : new Pedido { Id = id, Caminho = caminho, Mostrar = mostrar };
        }

        /// <summary>Caminho dentro do Meu Drive: sem "..", sem unidade, sem começar com \ e sem caracteres que o Windows não aceita.</summary>
        public static string Conferir(string caminho)
        {
            var c = (caminho ?? "").Trim();
            if (c.Length == 0 || c.Length > 400) return null;
            if (c.IndexOfAny(new[] { '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0 || c.Any(ch => ch < ' ')) return null;
            if (c.Split('\\').Any(p => p.Trim().Length == 0 || p == "." || p == "..")) return null;
            return c;
        }

        /// <summary>O arquivo no PC (com a terminação dos arquivos do Google, se for um), ou null.</summary>
        static string Achar(string completo)
        {
            if (File.Exists(completo) || Directory.Exists(completo)) return completo;
            return DoGoogle.Select(t => completo + t).FirstOrDefault(File.Exists);
        }

        public static void Abrir(Pedido p)
        {
            var web = "https://drive.google.com/open?id=" + Uri.EscapeDataString(p.Id);
            var raiz = Sites.PastaDoDrive();
            if (raiz == null) { Sites.AbrirComContaDaLoja(web); return; }
            var completo = Path.Combine(raiz, p.Caminho);
            // Anexo que acabou de ser enviado: o Drive do PC pode levar alguns segundos para baixar
            string achado = null;
            for (var i = 0; i < 20 && (achado = Achar(completo)) == null; i++) Thread.Sleep(500);
            if (achado != null && Directory.Exists(achado)) { Explorar("\"" + achado + "\""); return; }
            if (achado != null)
            {
                if (p.Mostrar) Explorar("/select,\"" + achado + "\"");
                else Process.Start(new ProcessStartInfo(achado) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(achado) ?? "" });
                return;
            }
            // Arquivo não está no PC, mas a pasta sim: abre a pasta
            var pasta = Path.GetDirectoryName(completo);
            if (p.Mostrar && pasta != null && Directory.Exists(pasta)) { Explorar("\"" + pasta + "\""); return; }
            MessageBox.Show("Ainda não chegou no Drive deste computador (pode levar alguns minutos):\n\n" + p.Caminho + "\n\nVou abrir no navegador.", "MC Launcher", MessageBoxButton.OK, MessageBoxImage.Information);
            Sites.AbrirComContaDaLoja(web);
        }

        static void Explorar(string argumentos) => Process.Start(new ProcessStartInfo("explorer.exe", argumentos) { UseShellExecute = true });
    }
}
