# BonziPrank (`Ratinho 3.exe`) — Assistente assustador estilo BonziBuddy

Prank não-destrutivo em C# que simula um assistente virtual estilo BonziBuddy
que vai ficando progressivamente mais inquietante, seguindo as regras de
[`../Rules.md`](../Rules.md).

**Nenhum ficheiro pessoal é apagado, movido ou danificado.** Todas as alterações
visuais e de atributos são temporárias e totalmente reversíveis.

## Funcionalidades

- **Sticker flutuante sempre por cima** (`StickerForm`): recorta o fundo preto da
  imagem (`assets\bonzi.jpg`) e mantém o gorila roxo visível por cima de
  aplicações e jogos em janela/borderless sem roubar foco, com balão de falas
  (`SpeechBubbleForm`).
- **Voz via Windows TTS** (`VoiceEngine` / `System.Speech.Synthesis`): fala em
  voz alta e escala em ritmo/tom com o tempo.
- **Ocultação de pastas por peso** (`FolderHider`): mede o tamanho das pastas do
  Ambiente de Trabalho e oculta-as da mais pesada para a mais leve usando apenas
  `FileAttributes.Hidden` (nunca apaga nem move ficheiros).
- **Escalação temporal**:
  - **Fase 0:** apresentação amigável/inquietante.
  - **Fase 1:** começa a ocultar pastas pesadas do Ambiente de Trabalho.
  - **Fase 2:** muda o papel de parede do Windows (guardando o original) e inicia
    **jumpscares** aleatórios.
  - **Fase 3:** intensifica falas, jumpscares e lança **falsos ecrãs azuis (BSOD)**
    puramente visuais que terminam e voltam ao normal ao fim de ~7 segundos (`Esc`
    também fecha).
- **Reações a processos** (`ProcessWatcher`):
  - Fecha `roblox.exe` / `RobloxPlayerBeta.exe` **15 segundos** após ser aberto.
  - Diz falas personalizadas quando abres `cmd`, `powershell`, `pwsh`, `taskmgr`,
    `WindowsTerminal`, `procexp`, ou quando tentas fechar o sticker (`Alt+F4`).
- **Arranque automático**: regista `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\BonziPrank`
  enquanto ativo (removido automaticamente ao parar ou com `Recuperar.bat`).

## Como usar

1. Duplo clique em `Ratinho 3.exe` (ou `BonziPrank.exe`).
   - Para testar sem arranque automático nem auto-apagamento, corre:
     `BonziPrank.exe --sem-autostart --sem-apagar`
2. Para parar: cria um ficheiro de texto chamado **`123.txt`** no Ambiente de
   Trabalho (também aceita `123.txt.txt`).

Ao parar, o programa:

- restaura todas as pastas ocultadas (`attrib -h` / `FileAttributes`);
- repõe a definição original de ficheiros ocultos do Explorer;
- repõe o papel de parede original do Windows;
- remove a entrada de arranque automático do registo;
- apaga os ficheiros temporários (`%TEMP%\BonziPrank_bg.png`, `%TEMP%\BonziPrank_orig_wp.*`, `estado.ini`);
- auto-apaga o executável (`BonziPrank.exe` / `Ratinho 3.exe`).

## Recuperação de emergência

- Duplo clique em `Recuperar.bat`. Ele pede ao programa para parar (`--parar`),
  ou força o fecho e executa `--restaurar`, repõe o atributo das pastas ocultadas
  e a chave `Explorer\Advanced\Hidden` a partir do `estado.ini`, restaura o papel
  de parede, remove o arranque automático do registo e limpa os ficheiros temporários.
- Podes correr o `Recuperar.bat` quantas vezes quiseres; é seguro, offline e
  idempotente.

## O que é alterado (e reposto)

| Alteração | Como é feita | Como é reposta |
|---|---|---|
| Pastas do desktop | Marca `FileAttributes.Hidden` da mais pesada para a mais leve | Remove o atributo oculto e repõe `Explorer\Advanced\Hidden` |
| Papel de parede | Guarda o original e aplica imagem temporária (`%TEMP%\BonziPrank_bg.png`) | Repõe o papel de parede original |
| Arranque automático | Chave `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\BonziPrank` | Removida ao parar ou via `Recuperar.bat` |
| Processos / UI | Sticker, balão de fala, jumpscares e falso BSOD | Fechados ao criar `123.txt` ou com `Recuperar.bat` |

## Compilação

Corre `compilar.bat` (usa o `csc.exe` do .NET Framework 4 e `System.Speech.dll`,
sem SDK nem internet) para gerar `BonziPrank.exe` com `assets\bonzi.jpg` embutido.

## Ficheiros

| Ficheiro | Para que serve |
|---|---|
| `src\` | Código C# (UI, voz, ocultação de pastas, papel de parede, recuperação, interop) |
| `assets\bonzi.jpg` | Imagem do sticker embutida no `.exe` ao compilar |
| `app.manifest` | Manifesto da aplicação |
| `compilar.bat` | Compila o `BonziPrank.exe` (`csc` do .NET Framework) |
| `Ratinho 3.exe` / `BonziPrank.exe` | O prank (auto-apaga-se ao parar) |
| `Recuperar.bat` | Recuperação de emergência (não precisa de internet) |
| `estado.ini` | Estado guardado enquanto corre (só existe durante o prank) |

## Notas de segurança

- Não apaga, encripta nem move ficheiros pessoais.
- Não usa a rede nem envia dados para lado nenhum.
- Os ecrãs azuis (BSOD) são puramente visuais e temporários.
- Tudo o que é alterado é reposto ao criar `123.txt` no Ambiente de Trabalho ou
  ao correr o `Recuperar.bat`.
