# Fake Rats — Pranks Não-Destrutivos

Coleção de pranks em **C#** para Windows que simulam comportamentos de vírus ou malware de forma **inofensiva, reversível e recuperável**, seguindo as diretrizes de [`Rules.md`](Rules.md).

> **Princípio base:** criar a ilusão de um vírus, nunca as suas consequências. Nenhum ficheiro pessoal é apagado, encriptado ou transmitido, e todos os projetos incluem mecanismo de paragem rápida e recuperação independente.

---

## Estrutura do Repositório

| Projeto | Executável | Pasta | Descrição |
|---|---|---|---|
| **Ratinho 1 — VerityAudio** | `Ratinho 1.exe` (`VerityAudio.exe`) | [`Audio Replacer/VerityAudio/`](Audio%20Replacer/VerityAudio/README.md) | Substitui o áudio do PC por um som embutido (sem afetar o Discord) |
| **Ratinho 2 — RansomPrank** | `Ratinho 2.exe` (`RansomPrank.exe`) | [`Ransomware Prank/`](Ransomware%20Prank/README.md) | Ecrã falso de ransomware, ocultação de ícones do desktop e bloqueio do Gestor de Tarefas |
| **Ratinho 3 — BonziPrank** | `Ratinho 3.exe` (`BonziPrank.exe`) | [`Bonzi Prank/`](Bonzi%20Prank/README.md) | Assistente flutuante estilo BonziBuddy com voz TTS, jumpscares, falso BSOD e ocultação de pastas |
| **Regras de Segurança** | — | [`Rules.md`](Rules.md) | Regras obrigatórias de segurança, recuperação e qualidade |

---

## Os Pranks

### 1. VerityAudio (`Ratinho 1.exe`)
- **O que faz:** Corre em segundo plano (sem janela, com permissões de administrador) e substitui o áudio do sistema pelo som embutido (`assets/verity.mp3`) sempre que outra aplicação reproduz som, pausando e retomando conforme o áudio do PC. O **Discord** continua a ouvir-se normalmente. Bloqueia o Gestor de Tarefas e regista arranque automático enquanto ativo.
- **Como parar:** Carregar na tecla **`INSERT`**.
- **Recuperação:** Executar [`Audio Replacer/VerityAudio/Recuperar.bat`](Audio%20Replacer/VerityAudio/Recuperar.bat) como administrador.
- **Mais detalhes:** [`Audio Replacer/VerityAudio/README.md`](Audio%20Replacer/VerityAudio/README.md)

### 2. RansomPrank (`Ratinho 2.exe`)
- **O que faz:** Mostra um ecrã falso de ransomware a pedir `0,05 BTC` (endereço de demonstração inválido), esconde os ícones e pastas do Ambiente de Trabalho (`SysListView32`) e bloqueia o Gestor de Tarefas enquanto está ativo. Nada é encriptado nem alterado nos ficheiros.
- **Como parar:** Introduzir **`123`** no campo **"Chave de desencriptação"** e clicar em **VALIDAR**.
- **Recuperação:** Executar [`Ransomware Prank/Recuperar.bat`](Ransomware%20Prank/Recuperar.bat) como administrador.
- **Mais detalhes:** [`Ransomware Prank/README.md`](Ransomware%20Prank/README.md)

### 3. BonziPrank (`Ratinho 3.exe`)
- **O que faz:** Mostra um sticker flutuante sempre no topo com voz via Windows TTS que escala em intensidade ao longo do tempo: oculta pastas do Ambiente de Trabalho por tamanho (apenas com `FileAttributes.Hidden`), altera o papel de parede (guardando o original), lança jumpscares e falsos ecrãs azuis (BSOD visuais que fecham em ~7s ou com `Esc`), e reage a processos abertos (como Roblox e terminais).
- **Como parar:** Criar um ficheiro de texto chamado **`123.txt`** no Ambiente de Trabalho.
- **Modo de teste (sem arranque automático nem auto-apagamento):** `BonziPrank.exe --sem-autostart --sem-apagar`
- **Recuperação:** Executar [`Bonzi Prank/Recuperar.bat`](Bonzi%20Prank/Recuperar.bat).
- **Mais detalhes:** [`Bonzi Prank/README.md`](Bonzi%20Prank/README.md)

---

## Compilação

Cada projeto é compilado de forma independente através do respetivo script `compilar.bat` (utilizando o compilador `csc` do .NET Framework no Windows):

- `Audio Replacer/VerityAudio/compilar.bat`
- `Ransomware Prank/compilar.bat`
- `Bonzi Prank/compilar.bat`

---

## Segurança e Recuperação

Todos os projetos cumprem as regras definidas em [`Rules.md`](Rules.md):

- **Sem danos:** Nenhum ficheiro pessoal é apagado, corrompido ou encriptado.
- **Sem rede:** Nenhuma informação é enviada ou recolhida.
- **Recuperação independente:** Cada pasta inclui um `Recuperar.bat` idempotente (funciona offline e mesmo após encerramento forçado ou reinício).
- **Uso responsável:** Executar apenas em ambientes autorizados, controlados ou máquinas virtuais de teste.
