# GameModeHub para Nintendo Switch (0.1)

Programa homebrew (`.nro`) que manda os saves dos jogos do Switch para o PC, pela rede de casa, e traz de volta.
Precisa de um Switch **desbloqueado** (Atmosphère) e do GameModeHub 3.4.41 ou mais novo no PC, edição Padrão.

## Usar
1. Copie `GameModeHub-Switch.nro` para a pasta `switch` do cartão SD.
2. No PC: GameModeHub → Sincronizar na nuvem → **Saves do Switch**. Deixe aberto.
3. No Switch, abra o menu homebrew (pelo Álbum ou segurando R ao abrir um jogo) e escolha GameModeHub.
4. Ele acha o PC sozinho. Digite o código de 6 números que aparece no PC. É só na primeira vez.
5. Escolha o jogo e aperte **A**.

| Botão | Faz |
|---|---|
| A | Envia o save do jogo |
| X | Envia todos |
| Y | Traz um save do PC |
| L / R | Troca de usuário |
| − | Pareia ou troca de PC |
| + | Sai |

A tela de toque também funciona.

## O que ele faz com o save
- O save do jogo é aberto **só para leitura**. O programa nunca grava nele.
- O PC guarda as 10 cópias mais novas por jogo e por usuário. Se houver Eden (ou outro da mesma família), também coloca o save nele.
- "Trazer do PC" cria um backup em `JKSV/<jogo>/PC <data>`. Quem restaura é o [JKSV](https://github.com/J-D-K/JKSV).

## Compilar
devkitPro com devkitA64 e libnx (nada além do básico): `sh compilar.sh`.
Letras, JPEG dos ícones e rede são próprios; a fonte é a do próprio Switch.

| Arquivo | Conteúdo |
|---|---|
| `source/main.c` | Lista de jogos, enviar, trazer, parear |
| `source/rede.c` | HTTP, SHA-256 e busca do PC na rede |
| `source/tela.c` | Desenho e leitor de fonte TrueType |
| `source/jpeg.c` | Leitor de JPEG dos ícones |
