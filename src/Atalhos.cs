using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace MCLauncher
{
    /// <summary>
    /// Atalho do Windows criado no MC Hub: "mchub://atalho/C%3A%5CPasta%5CPrograma.exe".
    /// Só abre arquivo ou pasta que existe, sem parâmetros. Na primeira vez de cada caminho, neste PC, pergunta antes.
    /// </summary>
    public static class Atalhos
    {
        const string Prefixo = "mchub://atalho/";
        static string Liberados => Path.Combine(Instalacao.Pasta, "atalhos-liberados.txt");

        /// <summary>O caminho pedido, já conferido (sem abrir nada). null = não é atalho ou não é um caminho aceito.</summary>
        public static string CaminhoPedido(string[] args)
        {
            if (args.Length != 1 || !args[0].StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase)) return null;
            string texto;
            try { texto = Uri.UnescapeDataString(args[0].Substring(Prefixo.Length).TrimEnd('/')); }
            catch { return null; }
            return Conferir(texto);
        }

        /// <summary>"C:\..." ou "%LocalAppData%\...", sem aspas, sem parâmetros e sem "..". Devolve o caminho completo.</summary>
        public static string Conferir(string texto)
        {
            var t = (texto ?? "").Trim().Trim('"').Trim();
            if (t.Length == 0 || t.Length > 260) return null;
            if (!Regex.IsMatch(t, @"\A([A-Za-z]:\\|%[A-Za-z_]+%\\)")) return null;
            if (t.IndexOfAny(new[] { '"', '<', '>', '|', '?', '*', '\n', '\r', '\t' }) >= 0) return null;
            if (t.Split('\\').Any(p => p == "..")) return null;
            var completo = Environment.ExpandEnvironmentVariables(t);
            if (completo.Contains("%") || !Regex.IsMatch(completo, @"\A[A-Za-z]:\\")) return null;
            try { return Path.GetFullPath(completo); }
            catch { return null; }
        }

        static HashSet<string> LerLiberados()
        {
            try { return new HashSet<string>(File.ReadAllLines(Liberados).Where(l => l.Length > 0), StringComparer.OrdinalIgnoreCase); }
            catch { return new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
        }

        static void Liberar(string caminho)
        {
            Directory.CreateDirectory(Instalacao.Pasta);
            File.AppendAllLines(Liberados, new[] { caminho });
        }

        /// <summary>Abre o arquivo ou a pasta. Pergunta na primeira vez; mostra aviso se não existir.</summary>
        public static void Abrir(string caminho)
        {
            if (!File.Exists(caminho) && !Directory.Exists(caminho))
            {
                MessageBox.Show("Não achei neste computador:\n\n" + caminho + "\n\nConfira o caminho do atalho no MC Hub.", "MC Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!LerLiberados().Contains(caminho))
            {
                var r = MessageBox.Show("O MC Hub quer abrir neste computador:\n\n" + caminho + "\n\nAbrir? (Só pergunta na primeira vez.)", "MC Launcher", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (r != MessageBoxResult.Yes) return;
                try { Liberar(caminho); } catch (Exception e) { Instalacao.Registrar("atalho", e); }
            }
            var pasta = Directory.Exists(caminho) ? caminho : Path.GetDirectoryName(caminho);
            Process.Start(new ProcessStartInfo(caminho) { UseShellExecute = true, WorkingDirectory = pasta ?? "" });
        }
    }
}
