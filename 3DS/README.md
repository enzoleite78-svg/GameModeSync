# GameModeSync 3DS 0.9

Requer CFW e [Checkpoint](https://github.com/FlagBrew/Checkpoint). Faça primeiro um backup do jogo no Checkpoint.

1. Copie `GameModeSync-3DS.3dsx` para `sdmc:/3ds/` e abra pelo Homebrew Launcher.
2. No GameModeSync 0.10 do PC, ligue o servidor em Configurações. Selecione o PC ou digite o endereço e confirme com os seis números.
3. Confira o selo do jogo e escolha um backup para enviar à nuvem. Para trazer de volta, o app cria uma pasta nova em `sdmc:/3ds/Checkpoint/saves`. Confira o conteúdo e restaure pelo Checkpoint.

## Telas
- **SELECT** abre os ajustes de pareamento e idioma.
- **Tela de cima:** ícone do jogo (lido do próprio 3DS), nome **completo** em até 4 linhas, código e quantos backups o Checkpoint tem.
- **Tela de baixo:** lista/menu. O nome muito grande é encolhido para caber; o nome inteiro aparece em cima.
- **Tema:** **L/R** troca a cor de fundo entre cores prontas; **X** digita uma cor própria (`RRGGBB`, ex.: `1E2A3A`). O texto fica preto
  ou branco sozinho conforme o fundo. A cor é guardada em `sdmc:/3ds/GameModeSync3DS/config.txt` (4ª linha).
- **Ícone de jogo que não aparece?** Coloque o arquivo `.smdh` do jogo em `sdmc:/3ds/GameModeSync3DS/icones/<codigo>.smdh`
  (código = os dígitos depois do `0x` na pasta do Checkpoint, ex.: `00335`). Sem ícone, só o nome é mostrado.

## Para programadores
O código em `source/` separa interface, jogos, rede, SHA-256 e idiomas. O cliente identifica o PC por `/ping` e consulta `/3ds/estado` quando disponível.

## Compilar
Precisa do [devkitPro](https://devkitpro.org) com o pacote `3ds-dev` (inclui citro2d/citro3d). Dentro desta pasta: `make`.
(Ícone do app: `icon.png`, 48x48.) Para testar sem o aparelho dá para abrir o `.3dsx` no Azahar (pasta `user` portátil).