using System;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MCLauncher
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
#if DEBUG
            if (args.Length == 2 && args[0] == "--preparar") return Testar(args[1]);
            if (args.Length == 2 && args[0] == "--voltar") { new Atualizador(Catalogo.PorId(args[1])).VoltarVersao(); return 0; }
            // Só confere o caminho do atalho (sem abrir): grava em saida-atalho.txt
            if (args.Length == 2 && args[0] == "--conferir-drive") { var d = DriveLoja.Ler(new[] { args[1] }); System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "saida-drive.txt"), d == null ? "(recusado)" : d.Id + "|" + d.Caminho + "|" + (d.Mostrar ? "mostrar" : "abrir")); return 0; }
            if (args.Length == 2 && args[0] == "--conferir-atalho") { System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "saida-atalho.txt"), Atalhos.CaminhoPedido(new[] { args[1] }) ?? "(recusado)"); return 0; }
#endif
            var app = new Application { ShutdownMode = ShutdownMode.OnLastWindowClose };
            Tema.Aplicar(app);
            Instalacao.Migrar();
            Instalacao.Limpar();

            // Pasta ou arquivo do Drive da loja (anexos das pendências no MC Hub; "local" mostra o arquivo na pasta)
            if (DriveLoja.EhPedido(args))
            {
                var pedido = DriveLoja.Ler(args);
                try
                {
                    if (pedido == null) MessageBox.Show("Esse link do Drive não é aceito.", "MC Launcher");
                    else DriveLoja.Abrir(pedido);
                }
                catch (Exception e) { Instalacao.Registrar("drive", e); MessageBox.Show("Não deu para abrir no Drive.", "MC Launcher"); }
                Instalacao.AtualizarSe().GetAwaiter().GetResult();
                return 0;
            }

            // Atalho do Windows criado no MC Hub
            if (args.Length == 1 && args[0].StartsWith("mchub://atalho/", StringComparison.OrdinalIgnoreCase))
            {
                var caminho = Atalhos.CaminhoPedido(args);
                try
                {
                    if (caminho == null) MessageBox.Show("Esse atalho não tem um caminho aceito (ex.: C:\\Pasta\\Programa.exe).", "MC Launcher");
                    else Atalhos.Abrir(caminho);
                }
                catch (Exception e) { Instalacao.Registrar("atalho", e); MessageBox.Show("Não deu para abrir:\n\n" + caminho, "MC Launcher"); }
                Instalacao.AtualizarSe().GetAwaiter().GetResult();
                return 0;
            }

            var id = IdPedido(args);
            var prog = id == null ? null : Catalogo.PorId(id);
            if (prog != null && !prog.DeBaixar)
            {
                try { Sites.Abrir(prog); }
                catch (Exception e) { Instalacao.Registrar(id, e); MessageBox.Show("Não deu para abrir o " + prog.Nome + ".", "MC Launcher"); }
                Instalacao.AtualizarSe().GetAwaiter().GetResult();
                return 0;
            }
            if (prog != null)
            {
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.Startup += async (s, e) =>
                {
                    await new JanelaAbrir(prog).Executar();
                    await Task.Run(() => Instalacao.AtualizarSe());
                    app.Shutdown();
                };
                return app.Run();
            }

            string aviso = null;
            if (args.Length > 0 && id != null) aviso = "Este programa não está na lista. Feche e abra de novo daqui a pouco: o MC Launcher pode estar se atualizando.";
            try { Instalacao.Instalar(); }
            catch (Exception e) { Instalacao.Registrar("instalar", e); aviso = "Não deu para instalar: " + e.Message; }
            // A janela procura versão nova do launcher e dos programas assim que abre
            var janela = new JanelaInicio(aviso);
#if DEBUG
            // Foto da janela depois de procurar as atualizações (para conferir o visual): MCLAUNCHER_FOTO=arquivo.png
            var foto = Environment.GetEnvironmentVariable("MCLAUNCHER_FOTO");
            if (!string.IsNullOrEmpty(foto)) janela.Procurou += () => janela.Dispatcher.BeginInvoke(new Action(() => { janela.Foto(foto); app.Shutdown(); }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
#endif
            return app.Run(janela);
        }

        /// <summary>"mchub://abrir/fotoprint" ou "abrir fotoprint". Qualquer outra coisa é ignorada.</summary>
        public static string IdPedido(string[] args)
        {
            if (args.Length == 2 && args[0] == "abrir" && Regex.IsMatch(args[1], @"\A[a-z0-9-]{1,30}\z")) return args[1];
            if (args.Length != 1) return null;
            var m = Regex.Match(args[0], @"\Amchub://abrir/([a-z0-9-]{1,30})/?\z");
            return m.Success ? m.Groups[1].Value : null;
        }

#if DEBUG
        static int Testar(string id)
        {
            try
            {
                var a = new Atualizador(Catalogo.PorId(id));
                var aviso = a.Preparar((t, x) => { }, CancellationToken.None).GetAwaiter().GetResult();
                var e = a.LerEstado();
                System.IO.File.WriteAllText(System.IO.Path.Combine(Instalacao.Pasta, "saida.txt"), "ok|" + e.Versao + "|" + e.Anterior + "|" + e.Pular + "|" + aviso + "|" + System.IO.File.ReadAllText(a.Exe));
                return 0;
            }
            catch (Exception e)
            {
                System.IO.Directory.CreateDirectory(Instalacao.Pasta);
                System.IO.File.WriteAllText(System.IO.Path.Combine(Instalacao.Pasta, "saida.txt"), "erro|" + e.GetType().Name + "|" + e.Message);
                return 1;
            }
        }
#endif
    }
}
