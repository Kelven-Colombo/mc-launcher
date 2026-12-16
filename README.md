# MC Launcher

(Antes chamado MC Abridor.)

Abre os programas da MC Serviços no Windows, sempre na última versão publicada no GitHub.

- Um único `.exe` pequeno, sem administrador (usa o .NET Framework 4.8, que já vem no Windows 10/11).
- Na primeira vez, ele se instala em `%LocalAppData%\MC-Launcher` e registra os links `mchub://`, usados pelo MC Hub. Quem tinha o MC Abridor é levado para a pasta nova sozinho, com os programas e atalhos.
- A janela mostra o ícone de cada programa e, assim que abre, procura versão nova de todos. Quando há, aparece o botão **Atualizar** ao lado do **Abrir**: por ali, *Abrir* só abre a versão que já está no PC.
- Ao abrir um programa pelo MC Hub ou por um atalho: confere a última release, baixa se houver versão nova, valida o SHA-256, guarda a anterior e abre. Sem internet, abre a que já está no PC. Programa aberto só é trocado na próxima vez.
- Sites (WhatsApp, Bling, Canva…) abrem como aplicativo: usa o que já está instalado no Chrome ou no Edge; se não houver, abre em janela própria e deixa um atalho no menu Iniciar.
- O Drive abre a unidade da conta da loja no Windows; sem ela, abre o site.
- Só abre o que está na lista em `src/Catalogo.cs`, mais os **atalhos do Windows** criados no MC Hub (1.3.0): `mchub://atalho/<caminho>`. Aceita só caminho completo com unidade ou %variável%, sem parâmetros nem "..", de arquivo ou pasta que existe; na primeira vez de cada caminho, em cada PC, pergunta antes de abrir e guarda a resposta em `atalhos-liberados.txt` (`src/Atalhos.cs`).
- **Drive da loja** (1.4.0): `mchub://drive/<id>/<caminho>` abre uma pasta ou arquivo criado pelo MC Hub (anexos das pendências) no Drive do Windows da conta da loja. O caminho é dentro do Meu Drive e só vale dentro de `MC Hub\`, sem "..". Espera até 10 s o Drive baixar um arquivo novo; sem o Drive da loja no PC, ou se ainda não chegou, abre no navegador (`src/DriveLoja.cs`).
- **Mostrar no Explorador** (1.5.0): `mchub://local/<id da pasta>/<caminho do arquivo>` abre o Explorador na pasta do arquivo com ele selecionado (botão de pasta dos anexos no MC Hub). Desde a 1.5.0 os dois links aceitam qualquer caminho dentro do Meu Drive (não só `MC Hub\`), ainda sem "..", unidade ou caractere inválido. Arquivos do Google (Docs, Planilhas…) são achados pela terminação `.gdoc`, `.gsheet`…; arquivo que ainda não chegou abre a pasta.
- O próprio launcher também se atualiza (confere ao abrir a janela; vale na próxima vez que abrir).

Baixar: **[MC-Launcher.exe](https://github.com/Kelven-Colombo/mc-launcher/releases/latest/download/MC-Launcher.exe)**. Não é assinado: na primeira vez o Windows mostra "o Windows protegeu o computador" → *Mais informações* → *Executar assim mesmo*.

## Desenvolver

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
python testes\testar.py
```

Na release, publique o `dist\MC-Launcher.exe`. Até a 1.5.0 as releases levavam também o `MC-Abridor.exe` (o mesmo programa com o nome antigo), para o MC Abridor 1.1 e o link antigo do MC Hub; desde a 1.6.0, não precisa mais.

O repositório se chamava `mc-abridor` e foi renomeado para `mc-launcher` em 03/12/2026, depois que todos os PCs da loja estavam na 1.2. O GitHub desvia o nome antigo para o novo; não crie outro repositório chamado `mc-abridor`, senão o desvio para de funcionar.

Ícone: `recursos\gerar-icone.ps1` desenha e grava `recursos\icone.ico`.

Programa com instalador (Downme, FotoPrint): `Tipo.Instalador`, com `ExeInstalado` (onde o programa fica), `Silencioso` (o que passar para instalar sem perguntas; `/S` por padrão) e, se o programa também se atualiza sozinho, `VersaoNoExe = true` (a versão vem do próprio .exe instalado, e não do que o launcher anotou). O FotoPrint é assim desde a 1.6.0: antes era um .exe solto na pasta do launcher, que é apagado na primeira vez que ele abre o FotoPrint instalado.

Programa novo: uma linha em `src/Catalogo.cs`, uma ferramenta no MC Hub e uma release com o `.exe` no repositório dele.
