using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MCLauncher
{
    /// <summary>Guarda, atualiza e abre um programa. O caminho do .exe é sempre o mesmo (menus e atalhos continuam valendo).</summary>
    public class Atualizador
    {
        public class Estado
        {
            public string Versao { get; set; }
            public string Anterior { get; set; }
            /// <summary>Versão recusada em "Voltar versão": não instala de novo, espera a próxima.</summary>
            public string Pular { get; set; }
        }

        readonly Programa prog;
        readonly string pasta;

        bool Instalador => prog.Tipo == Tipo.Instalador;
        public string Exe => Instalador ? prog.ExeInstalado : Path.Combine(pasta, prog.Arquivo);
        string ExeAnterior => Path.Combine(pasta, "anterior", prog.Arquivo);
        string ArqEstado => Path.Combine(pasta, "estado.json");

        public Atualizador(Programa p)
        {
            prog = p;
            pasta = Path.Combine(Instalacao.Pasta, "programas", p.Id);
        }

        public bool Instalado => File.Exists(Exe);
        public bool TemAnterior => !Instalador && File.Exists(ExeAnterior) && LerEstado().Anterior != null;

        /// <summary>A versão que está neste PC ("v1.8.5"), ou null.</summary>
        public string VersaoAtual(Estado e = null)
        {
            if (prog.VersaoNoExe && Instalado)
                try { var i = FileVersionInfo.GetVersionInfo(Exe); return "v" + i.FileMajorPart + "." + i.FileMinorPart + "." + i.FileBuildPart; } catch { }
            return (e ?? LerEstado()).Versao;
        }

        static Version Numero(string tag) => tag != null && Version.TryParse(tag.TrimStart('v', 'V'), out var v) ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0)) : null;

        /// <summary>A última publicada já está aqui (ou é mais velha que a daqui, ou foi recusada em "Voltar versão").</summary>
        public bool EmDia(string ultima, Estado e = null)
        {
            e = e ?? LerEstado();
            if (ultima == e.Pular) return true;
            var atual = VersaoAtual(e);
            if (ultima == atual) return true;
            var a = Numero(atual);
            var u = Numero(ultima);
            return a != null && u != null && a >= u;
        }

        public Estado LerEstado()
        {
            try { return new JavaScriptSerializer().Deserialize<Estado>(File.ReadAllText(ArqEstado)) ?? new Estado(); }
            catch { return new Estado(); }
        }

        void Gravar(Estado e)
        {
            var tmp = ArqEstado + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(e));
            File.Delete(ArqEstado);
            File.Move(tmp, ArqEstado);
        }

        /// <summary>
        /// Deixa o programa pronto para abrir. Devolve um aviso (não conseguiu atualizar, mas dá para usar) ou null.
        /// Só falha se não há nenhuma versão no PC. Com buscar = false, só baixa se ainda não houver nenhuma versão.
        /// </summary>
        public async Task<string> Preparar(Action<string, double> progresso, CancellationToken ct, bool buscar = true)
        {
            using (var trava = new Semaphore(1, 1, "MC-Launcher-" + prog.Id))
            {
                // Dois cliques seguidos: o segundo não baixa junto
                if (!trava.WaitOne(0)) throw new OperationCanceledException("ocupado");
                try { return await Task.Run(() => PrepararInterno(progresso, ct, buscar).GetAwaiter().GetResult()); }
                finally { trava.Release(); }
            }
        }

        async Task<string> PrepararInterno(Action<string, double> progresso, CancellationToken ct, bool buscar)
        {
            Directory.CreateDirectory(pasta);
            // Troca interrompida no meio (queda de energia): volta a anterior
            if (!Instalador && !Instalado && File.Exists(ExeAnterior))
            {
                File.Move(ExeAnterior, Exe);
                var e = LerEstado();
                Gravar(new Estado { Versao = e.Anterior ?? e.Versao });
            }
            if (Instalador && Instalado) LimparCopiaSolta();
            if (!buscar && Instalado) return null;
            try
            {
                var ultima = await GitHub.UltimaVersao(prog.Repo, ct).ConfigureAwait(false);
                var estado = LerEstado();
                if (ultima == null)
                    return Instalado ? null : throw new FileNotFoundException("O " + prog.Nome + " ainda não foi publicado.");
                if (Instalado && EmDia(ultima, estado)) return null;
                if (Instalado && EmUso()) return null; // aberto agora: atualiza na próxima vez

                progresso(Instalado ? "Atualizando" : "Baixando", 0);
                var pacote = await GitHub.Pacote(prog.Repo, ultima, prog.Arquivo, ct).ConfigureAwait(false);
                var novo = Path.Combine(pasta, "novo.tmp");
                await GitHub.Baixar(pacote, novo, x => progresso(null, x), ct).ConfigureAwait(false);
                if (Instalado && EmUso()) { File.Delete(novo); return null; }
                if (Instalador) { progresso("Instalando", 1); Instalar(novo, ultima); }
                else Trocar(novo, estado, ultima);
                return null;
            }
            catch (Exception e)
            {
                if (!Instalado) throw;
                if (ct.IsCancellationRequested) return null;
                Instalacao.Registrar(prog.Id, e);
                return "Não deu para procurar versão nova. Abrindo a que já está neste PC.";
            }
        }

        /// <summary>Versão nova publicada que ainda não está neste PC; null se não há (ou se não está instalado).</summary>
        public async Task<string> Novidade(CancellationToken ct)
        {
            if (!Instalado) return null;
            var ultima = await GitHub.UltimaVersao(prog.Repo, ct).ConfigureAwait(false);
            return ultima == null || EmDia(ultima) ? null : ultima;
        }

        /// <summary>Roda o instalador sem perguntas e confere se o programa apareceu.</summary>
        void Instalar(string novo, string versao)
        {
            var inst = Path.Combine(pasta, prog.Arquivo);
            File.Delete(inst);
            File.Move(novo, inst);
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(inst, prog.Silencioso) { UseShellExecute = false }))
                {
                    if (!p.WaitForExit(300000)) throw new TimeoutException("O instalador não terminou.");
                    if (p.ExitCode != 0 || !Instalado) throw new InvalidDataException("O instalador do " + prog.Nome + " não funcionou.");
                }
                Gravar(new Estado { Versao = versao });
            }
            finally { try { File.Delete(inst); } catch { } }
            LimparCopiaSolta();
        }

        /// <summary>
        /// O programa passou de .exe solto (guardado aqui) para instalador: apaga a cópia velha e aponta para o instalado o
        /// ícone dos atalhos que usavam ela. Se a cópia velha estiver aberta, tenta de novo na próxima vez.
        /// </summary>
        void LimparCopiaSolta()
        {
            var velho = Path.Combine(pasta, Path.GetFileName(prog.ExeInstalado));
            if (!File.Exists(velho) && !Directory.Exists(Path.Combine(pasta, "anterior"))) return;
            try { Instalacao.TrocarIcone(velho, Exe); } catch (Exception e) { Instalacao.Registrar(prog.Id, e); }
            try { if (File.Exists(velho)) File.Delete(velho); } catch { return; }
            try { Directory.Delete(Path.Combine(pasta, "anterior"), true); } catch { }
        }

        void Trocar(string novo, Estado estado, string versao)
        {
            if (!Instalado)
            {
                File.Move(novo, Exe);
                Gravar(new Estado { Versao = versao });
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ExeAnterior));
            File.Delete(ExeAnterior);
            File.Move(Exe, ExeAnterior);
            try { File.Move(novo, Exe); }
            catch { File.Move(ExeAnterior, Exe); throw; }
            Gravar(new Estado { Versao = versao, Anterior = estado.Versao });
        }

        /// <summary>Troca pela versão anterior e não instala de novo a que deu problema.</summary>
        public void VoltarVersao()
        {
            if (EmUso()) throw new InvalidOperationException("Feche o " + prog.Nome + " antes.");
            var e = LerEstado();
            var tmp = Path.Combine(pasta, "troca.tmp");
            File.Delete(tmp);
            File.Move(Exe, tmp);
            try { File.Move(ExeAnterior, Exe); }
            catch { File.Move(tmp, Exe); throw; }
            File.Delete(tmp);
            Gravar(new Estado { Versao = e.Anterior, Pular = e.Versao });
        }

        public bool EmUso()
        {
            try { using (new FileStream(Exe, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        public void Abrir()
        {
            try { Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Exe) }); }
            catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { } // recusou o administrador
        }
    }
}
