using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MCLauncher
{
    public enum Tipo
    {
        /// <summary>Um .exe único, guardado na pasta do launcher</summary>
        Exe,
        /// <summary>Instalador silencioso; o programa fica onde ele instala</summary>
        Instalador,
        /// <summary>Site aberto em janela própria</summary>
        Site,
        /// <summary>Pasta do Google Drive da loja neste PC</summary>
        Drive,
    }

    public class Programa
    {
        public Tipo Tipo;
        public string Id, Nome, Descricao, Repo, Arquivo;
        /// <summary>Instalador: onde fica o .exe depois de instalado</summary>
        public string ExeInstalado;
        /// <summary>Instalador: o que passar para ele instalar sem perguntas</summary>
        public string Silencioso = "/S";
        /// <summary>Instalador: a versão instalada vem do próprio .exe (o programa também se atualiza sozinho)</summary>
        public bool VersaoNoExe;
        /// <summary>Site e Drive: endereço</summary>
        public string Url;
        /// <summary>Site: identificação do aplicativo no Chrome, se conhecida</summary>
        public string AppId;
        public bool DeBaixar => Tipo == Tipo.Exe || Tipo == Tipo.Instalador;
    }

    /// <summary>
    /// Os programas que o launcher conhece. Fica dentro do .exe de propósito: um site não consegue
    /// pedir para abrir ou baixar nada fora desta lista. Programa novo = versão nova do launcher (ele se atualiza).
    /// </summary>
    public static class Catalogo
    {
        public const string RepoLauncher = "Kelven-Colombo/mc-launcher";
        /// <summary>Nome do .exe até a 1.1 (a pasta antiga e o link de download do MC Hub ainda usam este nome).</summary>
        public const string ArquivoAntigo = "MC-Abridor.exe";
        public const string ArquivoLauncher = "MC-Launcher.exe";

        public static readonly IReadOnlyList<Programa> Programas = new[]
        {
            // Desde a 1.6.0 pelo instalador do FotoPrint (1.8.5 ou mais nova). Até a 1.5.0 era um .exe solto na pasta do launcher.
            new Programa { Id = "fotoprint", Nome = "FotoPrint", Descricao = "Impressão de fotos em layouts", Repo = "Kelven-Colombo/FotoPrint", Arquivo = "FotoPrint-Instalar.exe", Tipo = Tipo.Instalador,
                ExeInstalado = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\FotoPrint\FotoPrint.exe"),
                Silencioso = "--instalar --silencioso", VersaoNoExe = true },
            new Programa { Id = "kbench", Nome = "K-Bench", Descricao = "Manutenção e diagnóstico do PC", Repo = "Kelven-Colombo/K-Bench", Arquivo = "K-Bench.exe" },
            new Programa { Id = "downme", Nome = "Downme", Descricao = "Baixar música e vídeo do YouTube", Repo = "Kelven-Colombo/Downme", Arquivo = "Downme-Setup.exe", Tipo = Tipo.Instalador,
                ExeInstalado = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\downme\Downme.exe") },
            Site("whatsapp", "WhatsApp", "https://web.whatsapp.com/", "hnpfjngllnobngcgfapefoaidbinmjnm"),
            Site("bling", "Bling", "https://www.bling.com.br/login", "pniffphgggpjnipjgeknoafcdeicbebp"),
            Site("canva", "Canva", "https://www.canva.com/", "mnnncmnfcndlghkomlbaadoonfnjcadg"),
            Site("ilovepdf", "iLovePDF", "https://www.ilovepdf.com/pt", "cpgfljcodedmbocgbmamaijljkjhijfo"),
            Site("iloveimg", "iLoveIMG", "https://www.iloveimg.com/pt", "iokodndajfeejiakdkfmmbckbggjgdbf"),
            Site("chatgpt", "ChatGPT", "https://chatgpt.com/", null),
            Site("claude", "Claude", "https://claude.ai/", null),
            Site("gemini", "Gemini", "https://gemini.google.com/app", "gdfaincndogidkdcdkhapmbffkckdkhn"),
            new Programa { Id = "drive", Nome = "Drive", Tipo = Tipo.Drive, Url = "https://drive.google.com/drive/my-drive" },
        };

        static Programa Site(string id, string nome, string url, string appId) => new Programa { Id = id, Nome = nome, Url = url, AppId = appId, Tipo = Tipo.Site };

        public static Programa PorId(string id) => Programas.FirstOrDefault(p => p.Id == id);
    }
}
