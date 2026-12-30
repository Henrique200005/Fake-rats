# RansomPrank (`Ratinho 2.exe`) — Prank de "ransomware"

Mostra um ecrã falso de ransomware a pedir **0,05 BTC**, esconde os **ícones e
pastas do ambiente de trabalho** e **desativa o Gestor de Tarefas** enquanto
corre.

**Nada é encriptado, apagado ou enviado para lado nenhum.** O endereço Bitcoin
mostrado é de demonstração (uma carteira verdadeira rejeita-o), por isso não é
possível enviar dinheiro. O objetivo é só a ilusão.

O programa pede **permissões de administrador** (UAC), porque é preciso admin
para desativar o Gestor de Tarefas de forma fiável.

## Como usar

1. Duplo clique em `Ratinho 2.exe` (ou `RansomPrank.exe`) e aceita o pedido de administrador.
2. Aparece o ecrã do "resgate", os ícones do desktop desaparecem e o Gestor de
   Tarefas fica bloqueado.
3. Para parar: escreve **`123`** na caixa **"Chave de desencriptação"** e clica
   em **VALIDAR**.

Ao parar, o programa:

- volta a mostrar os ícones/pastas do ambiente de trabalho;
- volta a ativar o Gestor de Tarefas;
- apaga o `estado.ini`;
- apaga-se a si próprio (`RansomPrank.exe` / `Ratinho 2.exe`).

Nenhum ficheiro pessoal é tocado.

## Recuperação de emergência

- Duplo clique em `Recuperar.bat` e aceita o UAC. Ele para o prank (`--parar`),
  repõe o Gestor de Tarefas (`DisableTaskMgr`), volta a mostrar os ícones do
  ambiente de trabalho (sem precisar de reiniciar o Explorer) e limpa o `estado.ini`.
- Se o PC reiniciar ou o programa for morto à força, corre o `Recuperar.bat` —
  os ícones voltam e o `DisableTaskMgr` é removido.
- Podes correr o `Recuperar.bat` quantas vezes quiseres; é seguro e idempotente.

## O que é alterado (e reposto)

| Alteração | Como é feita | Como é reposta |
|---|---|---|
| Ecrã de resgate | Janela WinForms sempre no topo, a cobrir o ecrã | Fecha ao validar `123` |
| Ícones/pastas do desktop | Esconde a janela `SysListView32` do Explorer | Volta a mostrá-la (sem reiniciar o Explorer) |
| Gestor de Tarefas | Política `HKCU\...\Policies\System\DisableTaskMgr` + fecho do `taskmgr` + atalho `Ctrl+Shift+Esc` engolido | Valor original reposto a partir do `estado.ini` |

Não há arranque automático nem persistência: quando o prank para, não fica nada.

## Compilação

Corre `compilar.bat` (usa o `csc.exe` do .NET Framework 4, sem SDK nem internet)
para gerar `RansomPrank.exe`.

## Ficheiros

| Ficheiro | Para que serve |
|---|---|
| `src\` | Código C# (interface, desktop, Gestor de Tarefas, recuperação) |
| `app.manifest` | Manifesto UAC (pede privilégios de administrador) |
| `compilar.bat` | Compila o `RansomPrank.exe` (`csc` do .NET Framework) |
| `Ratinho 2.exe` / `RansomPrank.exe` | O prank (auto-apaga-se ao parar) |
| `Recuperar.bat` | Recuperação de emergência (não precisa de internet) |
| `estado.ini` | Estado guardado enquanto corre (só existe durante o prank) |

## Notas de segurança

- Não encripta, apaga nem altera ficheiros pessoais.
- Não usa a rede nem envia dados.
- O endereço BTC é falso: nenhum pagamento é possível.
- Tudo o que é alterado é reposto com a chave `123` ou com o `Recuperar.bat`.
