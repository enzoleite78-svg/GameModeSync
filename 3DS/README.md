# GameModeHub 3DS (experimental)

Programa para o Nintendo 3DS (homebrew, precisa de CFW + [Checkpoint](https://github.com/FlagBrew/Checkpoint)) que leva os
**backups do Checkpoint** para o PC e traz de volta, pela rede local, usando o GameModeHub 3.4.21 ou mais novo
(a tela **Saves do 3DS** do app do PC aparece a partir da 3.4.22; subpastas a partir da 3.4.23).

- O PC grava no save do **Azahar** (ou Lime3DS / Citra) e guarda o save antigo em backup antes de trocar.
- No 3DS ele só lê/escreve nas pastas de backup do Checkpoint (`sdmc:/3ds/Checkpoint/saves`); quem restaura é o Checkpoint.
- Saves com subpastas funcionam (até 4 níveis e 128 arquivos). Feche o emulador antes de receber um save no PC.

## Como usar
1. Copie `GameModeHub-3DS.3dsx` para a pasta `3ds` do cartão SD e abra pelo Homebrew Launcher.
2. Na 1ª vez ele pede o endereço do PC, a porta e o código de 6 dígitos (GameModeHub → **Saves do 3DS**).
3. Escolha o jogo: **A** abre, depois **A** envia um backup ao PC ou **Y** recebe o save do PC (cria a pasta `GMH-PC` no Checkpoint).

## Telas (versão 0.7)
- **Tela de cima:** ícone do jogo (lido do próprio 3DS), nome **completo** em até 4 linhas, código e quantos backups o Checkpoint tem.
- **Tela de baixo:** lista/menu. O nome muito grande é encolhido para caber; o nome inteiro aparece em cima.
- **Tema:** **L/R** troca a cor de fundo entre cores prontas; **X** digita uma cor própria (`RRGGBB`, ex.: `1E2A3A`). O texto fica preto
  ou branco sozinho conforme o fundo. A cor é guardada em `sdmc:/3ds/GameModeHub3DS/config.txt` (4ª linha).
- **Ícone de jogo que não aparece?** Coloque o arquivo `.smdh` do jogo em `sdmc:/3ds/GameModeHub3DS/icones/<codigo>.smdh`
  (código = os dígitos depois do `0x` na pasta do Checkpoint, ex.: `00335`). Sem ícone, só o nome é mostrado.

## Para programadores
Tudo está em `source/main.c`, comentado por seções: tema, texto (citro2d), ícone/SMDH, tela, configuração, HTTP, pareamento, listas, enviar, receber.
O cabeçalho do arquivo descreve o protocolo com o PC (`/pair`, `/3ds/jogos`, `/3ds/baixar`, `/3ds/enviar`, `/3ds/confirmar`).
Visão geral do projeto inteiro: `ARQUITETURA.md` na raiz do repositório.

## Compilar
Precisa do [devkitPro](https://devkitpro.org) com o pacote `3ds-dev` (inclui citro2d/citro3d). Dentro desta pasta: `make`.
(Ícone do app: `icon.png`, 48x48.) Para testar sem o aparelho dá para abrir o `.3dsx` no Azahar (pasta `user` portátil).
