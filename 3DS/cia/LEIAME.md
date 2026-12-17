# Como gerar o GameModeSync-3DS.cia (instalar na tela inicial do 3DS)

O `.cia` instala o programa como um app com ícone no menu HOME, sem precisar abrir pelo Homebrew Launcher.
O programa é o mesmo do `.3dsx`; só muda o "embrulho".

## Arquivos desta pasta
- `app.rsf` — descritor do app (nome, id `0xF9A21`, permissões: cartão SD, rede, lista de títulos). Lido pelo `makerom`.
- `banner.png` (256x128) e `silencio.wav` — viram o banner que aparece ao selecionar o app no HOME.
- O ícone vem do `icon.png` da pasta acima (48x48).

## Ferramentas (código aberto, só para o PC; **não** estão no repositório)
- `makerom` v0.19.0 — https://github.com/3DSGuy/Project_CTR/releases (arquivo `makerom-…-win_x86_64.zip`)
- `bannertool` 1.2.3 — https://github.com/carstene1ns/3ds-bannertool/releases (cópia mantida do bannertool original)

## Passos (PowerShell; ajuste os caminhos)
```
make                                     # gera GameModeSync-3DS.elf e .smdh (devkitPro)
bannertool makebanner -i cia\banner.png -a cia\silencio.wav -o banner.bnr
bannertool makesmdh -s "GameModeSync 3DS" -l "Saves do 3DS para o PC (GameModeSync)" -p "e_Almeida25" -i icon.png -o icon.icn
makerom -f cia -o GameModeSync-3DS.cia -elf GameModeSync-3DS.elf -rsf cia\app.rsf -icon icon.icn -banner banner.bnr -exefslogo -target t
```

## Instalar no 3DS
Copie o `.cia` para o cartão SD, abra o **FBI** (ou outro instalador de CIA) → SD → o arquivo → *Install CIA*.
Para remover: FBI → Titles → o app → *Delete Title*.

## Avisos
- Testado só no emulador Azahar (instala, aparece com o ícone e abre). **Não foi testado num 3DS de verdade.**
  O emulador ignora as permissões do `app.rsf`; no aparelho, se o app fechar sozinho ao abrir, o problema provavelmente está nelas.
- Ao rodar como app instalado, as pastas e o `config.txt` (`sdmc:/3ds/GameModeSync3DS/`) são os mesmos do `.3dsx`.
- Instalar e remover um `.cia` não mexe nos seus jogos nem nos saves; mas só instale arquivos que você mesmo gerou ou baixou da release oficial.
