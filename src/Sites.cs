using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MCLauncher
{
    /// <summary>Abre os sites como aplicativos (janela própria) e o Drive instalado no Windows.</summary>
    public static class Sites
    {
        const string AppMcHub = "ncolmgchpgmjfbfkbblffahfhglomcnn";
        const string ContaDaLoja = "mc.servicos07@gmail.com";

        class App
        {
            public string Nome, Alvo, Args, AppId, Perfil;
        }

        public static void Abrir(Programa p)
        {
            if (p.Tipo == Tipo.Drive) { AbrirDrive(p); return; }
            var apps = Instalados();
            // 1. Já instalado no Chrome/Edge: abre o próprio aplicativo
            var app = apps.FirstOrDefault(a => a.AppId == p.AppId) ?? apps.FirstOrDefault(a => MesmoNome(a.Nome, p.Nome));
            if (app != null) { Iniciar(app.Alvo, app.Args); return; }
            // 2. Não está: abre em janela própria, no perfil em que está o MC Hub, e deixa o atalho no menu Iniciar
            var hub = apps.FirstOrDefault(a => a.AppId == AppMcHub) ?? apps.FirstOrDefault(a => MesmoNome(a.Nome, "MC Hub"));
            var navegador = hub != null ? NavegadorDe(hub.Alvo) : Navegador();
            if (navegador == null) { Iniciar(p.Url, ""); return; }
            var args = (hub?.Perfil != null ? "--profile-directory=\"" + hub.Perfil + "\" " : "") + "--app=" + p.Url;
            Iniciar(navegador, args);
            try { Atalho(p); } catch (Exception e) { Instalacao.Registrar(p.Id, e); }
        }

        /// <summary>"WhatsApp Web" e "WhatsApp" são o mesmo; "Claude Code" e "Claude", não.</summary>
        public static bool MesmoNome(string a, string b)
        {
            a = a.Trim(); b = b.Trim();
            return a.Equals(b, StringComparison.OrdinalIgnoreCase) || a.Equals(b + " Web", StringComparison.OrdinalIgnoreCase);
        }

        static void Iniciar(string alvo, string args) => Process.Start(new ProcessStartInfo(alvo, args) { UseShellExecute = true });

        /// <summary>Aplicativos de site instalados: atalhos do Chrome ou do Edge com --app-id.</summary>
        static List<App> Instalados()
        {
            var lista = new List<App>();
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            foreach (var raiz in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonPrograms })
            {
                string[] arquivos;
                try { arquivos = Directory.GetFiles(Environment.GetFolderPath(raiz), "*.lnk", raiz == Environment.SpecialFolder.DesktopDirectory ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories); }
                catch { continue; }
                foreach (var f in arquivos)
                {
                    try
                    {
                        dynamic l = shell.CreateShortcut(f);
                        string alvo = l.TargetPath, args = l.Arguments;
                        var id = Regex.Match(args, "--app-id=([a-p]{32})");
                        if (!id.Success || !Regex.IsMatch(alvo, @"\\(chrome|chrome_proxy|msedge|msedge_proxy)\.exe\z", RegexOptions.IgnoreCase) || !File.Exists(alvo)) continue;
                        var perfil = Regex.Match(args, "--profile-directory=(?:\"([^\"]+)\"|(\\S+))");
                        lista.Add(new App
                        {
                            Nome = Path.GetFileNameWithoutExtension(f),
                            Alvo = alvo,
                            Args = args,
                            AppId = id.Groups[1].Value,
                            Perfil = perfil.Success ? (perfil.Groups[1].Success ? perfil.Groups[1].Value : perfil.Groups[2].Value) : null,
                        });
                    }
                    catch { }
                }
            }
            return lista;
        }

        static string NavegadorDe(string alvo)
        {
            var exe = Regex.Replace(alvo, "_proxy\\.exe$", ".exe", RegexOptions.IgnoreCase);
            return File.Exists(exe) ? exe : Navegador();
        }

        static string Navegador()
        {
            foreach (var nome in new[] { "chrome.exe", "msedge.exe" })
                foreach (var raiz in new[] { Registry.CurrentUser, Registry.LocalMachine })
                    using (var k = raiz.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + nome))
                    {
                        var exe = (k?.GetValue("") as string)?.Trim('"');
                        if (exe != null && File.Exists(exe)) return exe;
                    }
            return null;
        }

        /// <summary>Atalho no menu Iniciar, com o ícone do site. Só cria uma vez.</summary>
        static void Atalho(Programa p)
        {
            var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Instalacao.PastaSites);
            var lnk = Path.Combine(pasta, p.Nome + ".lnk");
            if (File.Exists(lnk)) return;
            Directory.CreateDirectory(pasta);
            Instalacao.CriarAtalho(lnk, "abrir " + p.Id, p.Nome, Icone(p) ?? Instalacao.Exe);
        }

        static string Icone(Programa p)
        {
            try
            {
                var pasta = Path.Combine(Instalacao.Pasta, "icones");
                var ico = Path.Combine(pasta, p.Id + ".ico");
                if (File.Exists(ico)) return ico;
                byte[] png;
                using (var c = new HttpClient { Timeout = TimeSpan.FromSeconds(6) })
                    png = c.GetByteArrayAsync("https://www.google.com/s2/favicons?sz=64&domain=" + new Uri(p.Url).Host).GetAwaiter().GetResult();
                if (png.Length < 100 || png.Length > 500000 || png[0] != 0x89 || png[1] != 0x50) return null;
                // Tamanho do PNG (cabeçalho IHDR)
                int lado = (png[18] << 8) | png[19];
                if (lado < 16 || lado > 256) return null;
                Directory.CreateDirectory(pasta);
                using (var f = new BinaryWriter(File.Create(ico)))
                {
                    f.Write((short)0); f.Write((short)1); f.Write((short)1);
                    f.Write((byte)(lado % 256)); f.Write((byte)(lado % 256)); f.Write((short)0);
                    f.Write((short)1); f.Write((short)32); f.Write(png.Length); f.Write(22);
                    f.Write(png);
                }
                return ico;
            }
            catch { return null; }
        }

        /// <summary>A unidade do Drive da loja. Sem o Drive da loja no PC, abre o site.</summary>
        static void AbrirDrive(Programa p)
        {
            var raiz = PastaDoDrive();
            if (raiz != null) Iniciar("explorer.exe", "\"" + raiz + "\"");
            else Iniciar("https://accounts.google.com/AccountChooser?Email=" + Uri.EscapeDataString(ContaDaLoja) + "&continue=" + Uri.EscapeDataString(p.Url), "");
        }

        /// <summary>Abre o endereço do Google já escolhendo a conta da loja.</summary>
        public static void AbrirComContaDaLoja(string url) =>
            Iniciar("https://accounts.google.com/AccountChooser?Email=" + Uri.EscapeDataString(ContaDaLoja) + "&continue=" + Uri.EscapeDataString(url), "");

        public static string PastaDoDrive()
        {
            string unica = null;
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady) continue;
                    var nome = d.VolumeLabel ?? "";
                    // Com duas contas, o nome da unidade traz o e-mail; com uma só, é "Google Drive"
                    if (nome.StartsWith(ContaDaLoja, StringComparison.OrdinalIgnoreCase)) return MeuDrive(d.Name);
                    if (nome.Equals("Google Drive", StringComparison.OrdinalIgnoreCase)) unica = d.Name;
                }
                catch { }
            }
            return unica == null ? null : MeuDrive(unica);
        }

        static string MeuDrive(string raiz)
        {
            foreach (var n in new[] { "Meu Drive", "My Drive" })
                if (Directory.Exists(Path.Combine(raiz, n))) return Path.Combine(raiz, n);
            return raiz;
        }
    }
}
