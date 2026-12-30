# VerityAudio (`Ratinho 1.exe`) — Prank de áudio

Substitui o áudio de todo o PC pelo som do Verity, **sem loop**: sempre que um
programa começa a usar o áudio, o som toca **uma vez** e os outros programas
ficam abafados. Se o áudio parar (por exemplo, puseste o vídeo em pausa), o som
do Verity também **pausa**; quando o áudio volta, ele **retoma** de onde estava.
O **Discord** continua a ouvir-se normalmente.

O programa corre **sem janela** e pede sempre **permissões de administrador**
(UAC). O som vai **embutido no `.exe`** — quem recebe o programa **não precisa
do ficheiro `.mp3`**.

Enquanto corre, o Gestor de Tarefas fica bloqueado (`Ctrl+Shift+Esc` é engolido
e o `taskmgr` é fechado). O programa também se coloca no arranque do Windows,
a correr elevado e sem pedir UAC no logon.

## Como usar

1. Duplo clique em `Ratinho 1.exe` (ou `VerityAudio.exe`) e aceita o pedido de administrador.
2. O prank começa: áudio abafado (menos Discord), arranque automático ativado.
3. Para parar: carrega na tecla **INSERT**.

Ao parar, o programa:

- repõe o áudio de todas as aplicações;
- volta a ativar o Gestor de Tarefas;
- remove-se do arranque do Windows (tarefa agendada e/ou chave `Run`);
- apaga o som temporário que extraiu para `%TEMP%\VerityAudio`;
- apaga-se a si próprio (`VerityAudio.exe` / `Ratinho 1.exe` e `estado.ini`).

O teu ficheiro `.mp3` original **nunca** é apagado nem alterado.

## Recuperação de emergência

- Duplo clique em `Recuperar.bat` e aceita o UAC. Ele pede ao programa para
  parar (`--parar`), repõe o áudio (`--dessilenciar`), restaura o Gestor de
  Tarefas, remove o arranque automático e limpa os ficheiros temporários.
- Se o PC reiniciar ou o programa for morto à força, volta a correr o
  `Recuperar.bat` — ou inicia o prank outra vez: ele deteta o estado antigo
  (`estado.ini`) e repõe o áudio antes de começar.
- Podes correr o `Recuperar.bat` quantas vezes quiseres; é seguro e idempotente.

## Gestor de Tarefas

- `Ctrl+Shift+Esc` é engolido enquanto o prank corre (hook de teclado).
- Se o Gestor de Tarefas for aberto por outro caminho, o prank fecha-o.
- Como o programa corre como administrador, a política `DisableTaskMgr` também
  é aplicada (e revertida ao parar), cobrindo o Gestor de Tarefas elevado do
  Windows 11.
- Nada disto altera definições permanentes: ao parar, fica tudo como estava.

## Arranque com o Windows

- É criada a tarefa agendada `VerityAudio` (`ONLOGON`, `RL HIGHEST`), que
  arranca o programa elevado e sem janela em cada logon.
- Se a tarefa não puder ser criada, o programa usa a chave
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\VerityAudio` como reserva.
- Ambas são removidas quando o prank para.

## Compilação

Corre `compilar.bat` (usa o `csc.exe` do .NET Framework 4, sem SDK nem internet).
O executável gerado é `VerityAudio.exe` com `assets\verity.mp3` embutido.

Para trocar o som: substitui `assets\verity.mp3` por outro `.mp3` e corre o
`compilar.bat`.

## Ficheiros

| Ficheiro | Para que serve |
|---|---|
| `src\` | Código C# (áudio, deteção, recuperação, interop) |
| `assets\verity.mp3` | Som embutido no `.exe` ao compilar |
| `app.manifest` | Manifesto UAC (pede privilégios de administrador) |
| `compilar.bat` | Compila o `VerityAudio.exe` (`csc` do .NET Framework) |
| `Ratinho 1.exe` / `VerityAudio.exe` | O prank (auto-apaga-se ao parar) |
| `Recuperar.bat` | Recuperação de emergência (não precisa de internet) |
| `estado.ini` | Estado guardado enquanto corre (só existe durante o prank) |

## Notas de segurança

- Não apaga nem altera ficheiros pessoais.
- Não envia dados para lado nenhum.
- O consumo é mínimo (uma verificação de áudio a cada 250 ms).
- Tudo o que é alterado é reposto ao carregar em `INSERT` ou ao correr o
  `Recuperar.bat`.
