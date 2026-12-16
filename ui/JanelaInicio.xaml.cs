using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MCLauncher
{
    public partial class JanelaInicio : Window
    {
        /// <summary>Versão nova de cada programa, achada ao abrir a janela</summary>
        readonly Dictionary<string, string> novidades = new Dictionary<string, string>();
        /// <summary>Programa sendo aberto ou atualizado agora: os botões dele ficam desligados</summary>
        readonly HashSet<string> ocupados = new HashSet<string>();

        public JanelaInicio(string textoAviso)
        {
            InitializeComponent();
            Tema.Barra(this);
            var v = Instalacao.Versao;
            versao.Text = "MC Launcher " + v.Major + "." + v.Minor + "." + v.Build;
            if (textoAviso != null) Avisar(textoAviso);
            Montar();
            Activated += (s, e) => Montar();
            Loaded += async (s, e) => await Procurar();
        }

        void Avisar(string t)
        {
            aviso.Text = t;
            caixaAviso.Visibility = Visibility.Visible;
        }

        /// <summary>Procura versão nova de todos os programas e do próprio launcher, ao mesmo tempo.</summary>
        async Task Procurar()
        {
            situacao.Text = "Procurando atualizações…";
            var launcher = Task.Run(() => Instalacao.AtualizarSe(true));
            var falhou = false;
            using (var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                var buscas = Catalogo.Programas.Where(p => p.DeBaixar).Select(async p =>
                {
                    try { return (p, await Task.Run(() => new Atualizador(p).Novidade(prazo.Token))); }
                    catch (Exception e) { Instalacao.Registrar(p.Id, e); falhou = true; return (p, (string)null); }
                }).ToList();
                foreach (var (p, nova) in await Task.WhenAll(buscas))
                    if (nova != null) novidades[p.Id] = nova; else novidades.Remove(p.Id);
            }
            var novoLauncher = await launcher;
            Montar();
            var n = novidades.Count;
            situacao.Text = falhou ? "Sem internet? Não deu para procurar todas as atualizações."
                : n == 0 ? "Tudo em dia."
                : n == 1 ? "1 programa tem versão nova." : n + " programas têm versão nova.";
            if (novoLauncher != null) situacao.Text += " MC Launcher " + novoLauncher.TrimStart('v') + " baixado: vale na próxima vez que abrir.";
            Procurou?.Invoke();
        }

        public event Action Procurou;

#if DEBUG
        public void Foto(string arquivo)
        {
            var raiz = (FrameworkElement)Content;
            var w = raiz.ActualWidth + raiz.Margin.Left + raiz.Margin.Right; var h = raiz.ActualHeight + raiz.Margin.Top + raiz.Margin.Bottom;
            var dpi = VisualTreeHelper.GetDpi(this);
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(w * dpi.DpiScaleX), (int)(h * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            var fundo = new DrawingVisual();
            using (var dc = fundo.RenderOpen()) dc.DrawRectangle((Brush)FindResource("Fundo"), null, new Rect(0, 0, w, h));
            bmp.Render(fundo);
            bmp.Render(raiz);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using (var f = System.IO.File.Create(arquivo)) enc.Save(f);
        }
#endif

        void Montar()
        {
            lista.Children.Clear();
            foreach (var p in Catalogo.Programas) if (p.DeBaixar) lista.Children.Add(Linha(p));
        }

        UIElement Linha(Programa p)
        {
            var a = new Atualizador(p);
            var estado = a.Instalado ? a.LerEstado() : null;
            // Já atualizado por outro caminho (pelo MC Hub, por exemplo)
            if (novidades.TryGetValue(p.Id, out var nova) && (!a.Instalado || a.EmDia(nova, estado))) { novidades.Remove(p.Id); nova = null; }

            var nome = new TextBlock { Text = p.Nome, FontSize = 16, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
            var sub = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            sub.Text = p.Descricao + (!a.Instalado ? " · será baixado ao abrir" : a.VersaoAtual(estado) is string v ? " · " + v : "");
            sub.SetResourceReference(TextBlock.ForegroundProperty, "Texto3");
            if (nova != null)
            {
                var r = new System.Windows.Documents.Run(" · nova: " + nova) { FontWeight = FontWeights.SemiBold };
                r.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "OkTexto");
                sub.Inlines.Add(r);
            }

            var acoes = new WrapPanel { Margin = new Thickness(-10, 6, 0, -4) };
            acoes.Children.Add(Texto("Atalho na área de trabalho", () => { Instalacao.AtalhoNaMesa(p); Avisar("Atalho do " + p.Nome + " criado na área de trabalho."); }));
            if (a.TemAnterior)
                acoes.Children.Add(Texto("Voltar para " + estado.Anterior, () =>
                {
                    if (MessageBox.Show(this, "Voltar o " + p.Nome + " para a versão anterior? Ele fica nela até sair uma versão mais nova.", "MC Launcher", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                    a.VoltarVersao();
                    novidades.Remove(p.Id);
                    Avisar(p.Nome + " voltou para a versão anterior.");
                    Montar();
                }));

            var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textos.Children.Add(nome);
            textos.Children.Add(sub);
            textos.Children.Add(acoes);

            var ocupado = ocupados.Contains(p.Id);
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            if (nova != null)
            {
                var atualizar = new Button { Content = ComIcone(SetaBaixo, "Atualizar"), Margin = new Thickness(0, 0, 8, 0), IsEnabled = !ocupado, ToolTip = "Baixar a versão " + nova + " sem abrir" };
                atualizar.SetResourceReference(StyleProperty, "BotaoAtualizar");
                atualizar.Click += async (s, e) =>
                {
                    if (a.EmUso()) { Avisar("Feche o " + p.Nome + " para atualizar."); return; }
                    await Fazer(p, () => new JanelaAbrir(p, abrir: false).Executar());
                    if (a.EmDia(nova)) { novidades.Remove(p.Id); Avisar(p.Nome + " atualizado para " + nova + "."); Montar(); }
                };
                botoes.Children.Add(atualizar);
            }
            var abrir = new Button { Content = "Abrir", IsEnabled = !ocupado, ToolTip = a.Instalado ? "Abrir a versão que já está neste PC" : "Baixar e abrir" };
            // Aqui "Abrir" só abre a versão que já está no PC (baixa só se não houver nenhuma): atualizar é pelo botão ao lado
            abrir.Click += async (s, e) => await Fazer(p, () => new JanelaAbrir(p).Executar(buscar: false));
            botoes.Children.Add(abrir);

            var linha = new DockPanel();
            var icone = Icone(p, a);
            DockPanel.SetDock(icone, Dock.Left);
            DockPanel.SetDock(botoes, Dock.Right);
            linha.Children.Add(icone);
            linha.Children.Add(botoes);
            linha.Children.Add(textos);
            var cartao = new Border { Child = linha, Margin = new Thickness(0, 0, 0, 8) };
            cartao.SetResourceReference(StyleProperty, "CartaoEstilo");
            return cartao;
        }

        async Task Fazer(Programa p, Func<Task> acao)
        {
            ocupados.Add(p.Id);
            Montar();
            try { await acao(); }
            finally { ocupados.Remove(p.Id); Montar(); }
        }

        /// <summary>O ícone do .exe; antes de baixar, a inicial do nome.</summary>
        static FrameworkElement Icone(Programa p, Atualizador a)
        {
            const double lado = 48;
            var margem = new Thickness(0, 0, 14, 0);
            var img = Icones.De(a.Exe);
            if (img != null)
            {
                var i = new Image { Source = img, Width = lado, Height = lado, Margin = margem, VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                return i;
            }
            var letra = new TextBlock { Text = p.Nome.Substring(0, 1).ToUpperInvariant(), FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var b = new Border { Width = lado, Height = lado, CornerRadius = new CornerRadius(14), Child = letra, Margin = margem, VerticalAlignment = VerticalAlignment.Center };
            b.SetResourceReference(Border.BackgroundProperty, "Principal");
            return b;
        }

        static readonly Geometry SetaBaixo = Geometry.Parse("M12 4 V15 M7 10.5 L12 15.5 L17 10.5 M5 20 H19");

        static object ComIcone(Geometry g, string texto)
        {
            var desenho = new Path { Data = g, Width = 16, Height = 16, Stretch = Stretch.Uniform, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            desenho.SetResourceReference(Shape.StrokeProperty, "LigadoTexto");
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(desenho);
            sp.Children.Add(new TextBlock { Text = texto, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        Button Texto(string t, Action fazer)
        {
            var b = new Button { Content = t };
            b.SetResourceReference(StyleProperty, "BotaoTexto");
            b.Click += (s, e) => { try { fazer(); } catch (Exception x) { Avisar(x.Message); } };
            return b;
        }

        void Remover_Click(object s, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Remover o MC Launcher e os programas que ele baixou neste PC? Os trabalhos e configurações de cada programa ficam.", "MC Launcher", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { Instalacao.Remover(); Application.Current.Shutdown(); }
            catch (Exception x) { Avisar(x.Message); }
        }
    }
}
