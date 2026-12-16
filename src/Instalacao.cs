using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MCLauncher
{
    /// <summary>Instala o launcher no perfil do usuário (sem administrador), registra o mchub:// e se atualiza.</summary>
    public static class Instalacao
    {
        const string Chave = @"Software\Classes\mchub";

        public static readonly string Pasta = PastaBase();
        public static string Exe => Path.Combine(Pasta, Catalogo.ArquivoLauncher);
        static string Atual => Assembly.GetExecutingAssembly().Location;
        public static Version Versao => Assembly.GetExecutingAssembly().GetName().Version;
        static string Programas => Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        static string Atalho => Path.Combine(Programas, "MC Launcher.lnk");

        static string PastaBase()
        {
#if DEBUG
            var teste = Environment.GetEnvironmentVariable("MCLAUNCHER_PASTA");
            if (!string.IsNullOrEmpty(teste)) return teste;
#endif
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MC-Launcher");
        }

        /// <summary>Onde o launcher ficava quando se chamava MC Abridor (até a 1.1)</summary>
        static string PastaAntiga()
        {
#if DEBUG
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MCLAUNCHER_PASTA"))) return null;
#endif
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MC-Abridor");
        }

        public static bool Rodando => string.Equals(Atual, Exe, StringComparison.OrdinalIgnoreCase);

        /// <summary>Copia o .exe para a pasta dele e registra. Pode repetir à vontade.</summary>
        public static void Instalar()
        {
            Directory.CreateDirectory(Pasta);
            // Não troca um launcher mais novo, que já se atualizou, por este
            if (!Rodando && !(File.Exists(Exe) && VersaoDe(Exe) > Versao)) Substituir(() => File.Copy(Atual, Exe, true));
#if DEBUG
            // Teste numa pasta temporária: não mexe no mchub:// nem nos atalhos de verdade
            if (PastaAntiga() == null) return;
#endif
            using (var k = Registry.CurrentUser.CreateSubKey(Chave))
            {
                k.SetValue("", "URL:MC Hub");
                k.SetValue("URL Protocol", "");
                using (var i = k.CreateSubKey("DefaultIcon")) i.SetValue("", "\"" + Exe + "\",0");
                using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", "\"" + Exe + "\" \"%1\"");
            }
            CriarAtalho(Atalho, "", "MC Launcher", Exe);
        }

        static Version VersaoDe(string exe)
        {
            try { var i = FileVersionInfo.GetVersionInfo(exe); return new Version(i.FileMajorPart, i.FileMinorPart, i.FileBuildPart, i.FilePrivatePart); }
            catch { return new Version(0, 0); }
        }

        /// <summary>
        /// O MC Abridor virou MC Launcher: leva os programas baixados para a pasta nova, troca o mchub:// e os
        /// atalhos e apaga a pasta antiga. Se algo estiver aberto, tenta de novo na próxima vez.
        /// </summary>
        public static void Migrar()
        {
            var antiga = PastaAntiga();
            if (antiga == null || !Directory.Exists(antiga)) return;
            try
            {
                var exeAntigo = Path.Combine(antiga, Catalogo.ArquivoAntigo);
                Directory.CreateDirectory(Pasta);
                var tudo = true;
                foreach (var sub in new[] { "programas", "icones" }) tudo &= Mover(Path.Combine(antiga, sub), Path.Combine(Pasta, sub));
                Instalar();
                try { File.Delete(Path.Combine(Programas, "MC Abridor.lnk")); } catch { }
                foreach (var f in AtalhosPara(exeAntigo))
                {
                    try
                    {
                        dynamic a = Shell().CreateShortcut(f);
                        a.TargetPath = Exe;
                        a.WorkingDirectory = Pasta;
                        string icone = a.IconLocation ?? "";
                        if (icone.StartsWith(antiga + "\\", StringComparison.OrdinalIgnoreCase))
                            a.IconLocation = Pasta + icone.Substring(antiga.Length).Replace("\\" + Catalogo.ArquivoAntigo + ",", "\\" + Catalogo.ArquivoLauncher + ",");
                        a.Save();
                    }
                    catch { }
                }
                if (!tudo) return;
                // Este .exe pode ser o antigo, aberto agora: apaga depois de fechar
                if (Atual.StartsWith(antiga + "\\", StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 6 127.0.0.1 >nul & rmdir /s /q \"" + antiga + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
                else Directory.Delete(antiga, true);
            }
            catch (Exception e) { Registrar("migrar", e); }
        }

        /// <summary>Move a pasta; se a nova já existe, move só o que falta. Devolve false se algo ficou para trás.</summary>
        static bool Mover(string de, string para)
        {
            if (!Directory.Exists(de)) return true;
            try
            {
                if (!Directory.Exists(para)) { Directory.Move(de, para); return true; }
                foreach (var d in Directory.GetDirectories(de))
                {
                    var destino = Path.Combine(para, Path.GetFileName(d));
                    if (Directory.Exists(destino)) Directory.Delete(d, true); else Directory.Move(d, destino);
                }
                foreach (var f in Directory.GetFiles(de))
                {
                    var destino = Path.Combine(para, Path.GetFileName(f));
                    if (File.Exists(destino)) File.Delete(f); else File.Move(f, destino);
                }
                Directory.Delete(de, true);
                return true;
            }
            catch (Exception e) { Registrar("migrar", e); return false; }
        }

        /// <summary>Atalhos do launcher cujo ícone vem de um .exe que vai sumir passam a usar o ícone de outro.</summary>
        public static void TrocarIcone(string de, string para)
        {
            var shell = Shell();
            foreach (var f in AtalhosPara(Exe))
            {
                dynamic a = shell.CreateShortcut(f);
                string icone = a.IconLocation ?? "";
                if (!icone.StartsWith(de + ",", StringComparison.OrdinalIgnoreCase) && !string.Equals(icone, de, StringComparison.OrdinalIgnoreCase)) continue;
                a.IconLocation = para + ",0";
                a.Save();
            }
        }

        static dynamic Shell() => Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));

        /// <summary>Atalhos da área de trabalho e da pasta de sites que abrem por este .exe</summary>
        static System.Collections.Generic.List<string> AtalhosPara(string exe)
        {
            var achados = new System.Collections.Generic.List<string>();
            var shell = Shell();
            foreach (var pasta in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(Programas, PastaSites) })
            {
                string[] arquivos;
                try { arquivos = Directory.GetFiles(pasta, "*.lnk"); } catch { continue; }
                foreach (var f in arquivos)
                    try { if (string.Equals((string)shell.CreateShortcut(f).TargetPath, exe, StringComparison.OrdinalIgnoreCase)) achados.Add(f); } catch { }
            }
            return achados;
        }

        public static void AtalhoNaMesa(Programa p) =>
            CriarAtalho(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), p.Nome + ".lnk"), "abrir " + p.Id, p.Descricao, new Atualizador(p).Exe);

        /// <summary>Pasta do menu Iniciar com os sites abertos pelo launcher</summary>
        public const string PastaSites = "MC Hub";

        public static void CriarAtalho(string arquivo, string args, string descricao, string icone)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic a = shell.CreateShortcut(arquivo);
            a.TargetPath = Exe;
            a.Arguments = args;
            a.Description = descricao;
            a.WorkingDirectory = Pasta;
            a.IconLocation = icone + ",0";
            a.Save();
        }

        /// <summary>Um .exe aberto não pode ser apagado, mas pode ser renomeado.</summary>
        static void Substituir(Action por)
        {
            var velho = Exe + ".velho";
            if (File.Exists(Exe))
            {
                try { File.Delete(velho); } catch { velho = Exe + "." + Guid.NewGuid().ToString("N") + ".velho"; }
                File.Move(Exe, velho);
            }
            try { por(); }
            catch { if (!File.Exists(Exe) && File.Exists(velho)) File.Move(velho, Exe); throw; }
        }

        public static void Limpar()
        {
            try { foreach (var f in Directory.GetFiles(Pasta, "*.velho")) try { File.Delete(f); } catch { } } catch { }
        }

        /// <summary>
        /// O próprio launcher procura versão nova, no máximo a cada 6 horas (ou já, com jaJa). Vale na próxima
        /// abertura. Devolve a versão baixada, ou null se não havia nada novo.
        /// </summary>
        public static async Task<string> AtualizarSe(bool jaJa = false)
        {
            if (!Rodando) return null;
            try
            {
                var marca = Path.Combine(Pasta, "conferido.txt");
                if (!jaJa && File.Exists(marca) && DateTime.UtcNow - File.GetLastWriteTimeUtc(marca) < TimeSpan.FromHours(6)) return null;
                using (var prazo = new CancellationTokenSource(TimeSpan.FromMinutes(2)))
                {
                    var tag = await GitHub.UltimaVersao(Catalogo.RepoLauncher, prazo.Token).ConfigureAwait(false);
                    File.WriteAllText(marca, "");
                    if (tag == null || !Version.TryParse(tag.TrimStart('v'), out var nova)) return null;
                    var eu = Versao;
                    if (nova <= new Version(eu.Major, eu.Minor, eu.Build)) return null;
                    // Já baixada numa abertura anterior: só falta reabrir
                    if (VersaoDe(Exe) >= nova) return tag;
                    var pacote = await GitHub.Pacote(Catalogo.RepoLauncher, tag, Catalogo.ArquivoLauncher, prazo.Token).ConfigureAwait(false);
                    var novo = Exe + ".novo";
                    await GitHub.Baixar(pacote, novo, null, prazo.Token).ConfigureAwait(false);
                    Substituir(() => File.Move(novo, Exe));
                    return tag;
                }
            }
            catch (Exception e) { Registrar("launcher", e); return null; }
        }

        /// <summary>Tira o mchub://, os atalhos e os programas baixados. Os dados de cada programa ficam.</summary>
        public static void Remover()
        {
            Registry.CurrentUser.DeleteSubKeyTree(Chave, false);
            try { File.Delete(Atalho); } catch { }
            try { File.Delete(Path.Combine(Programas, "MC Abridor.lnk")); } catch { }
            foreach (var f in AtalhosPara(Exe)) try { File.Delete(f); } catch { }
            try { Directory.Delete(Path.Combine(Programas, PastaSites), true); } catch { }
            try { Directory.Delete(Path.Combine(Pasta, "programas"), true); } catch { }
            // O .exe em uso se apaga depois de fechar
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Pasta + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        public static void Registrar(string onde, Exception e)
        {
            try
            {
                var f = Path.Combine(Pasta, "erros.log");
                if (File.Exists(f) && new FileInfo(f).Length > 200000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + onde + "] " + e.GetType().Name + ": " + e.Message + Environment.NewLine);
            }
            catch { }
        }
    }
}
