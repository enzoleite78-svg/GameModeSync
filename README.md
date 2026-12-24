<div align="center">

<img src="imagens/icone.svg" width="110" alt="Ícone do GameModeSync" />

# GameModeSync

### Os seus saves iguais em todos os aparelhos.

**PC com Windows · Steam Deck · Android · Nintendo 3DS · Nintendo Switch · RetroArch · cartão R4**

Guarda os saves dos seus jogos e emuladores **na sua própria conta do Google Drive**, mantém tudo igual entre os aparelhos e **nunca troca um save sem guardar o anterior**.

[![Versão](https://img.shields.io/github/v/release/enzoleite78-svg/GameModeSync?include_prereleases&label=vers%C3%A3o&color=14A3A3)](https://github.com/enzoleite78-svg/GameModeSync/releases)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6)
![Steam Deck](https://img.shields.io/badge/Steam%20Deck-SteamOS-1A9FFF)
![Decky](https://img.shields.io/badge/plugin-Decky%20Loader-6E4AFF)
![Idiomas](https://img.shields.io/badge/idiomas-PT--BR%20%C2%B7%20EN%20%C2%B7%20ES-2FB36B)

[**⬇ Baixar**](https://github.com/enzoleite78-svg/GameModeSync/releases) · [Como funciona](#-como-funciona) · [Aparelhos](#-aparelhos) · [Instalar](#-instalar) · [Segurança dos saves](#-seus-saves-são-sagrados) · [Privacidade](PRIVACIDADE.md)

</div>

---

<p align="center">
  <img src="imagens/windows-jogos.png" width="49%" alt="GameModeSync no Windows: lista de jogos" />
  <img src="imagens/steamdeck-jogos.png" width="49%" alt="GameModeSync no Steam Deck: lista de jogos" />
</p>

## ✨ O que ele faz

Você joga no PC, continua no Steam Deck, passa pelo 3DS... e o save vai junto. Sem copiar arquivo na mão, sem pendrive, sem medo de perder progresso.

- ☁️ **A nuvem é sua.** Os saves ficam no **seu** Google Drive, na pasta `GameModeHub/Saves` (ou numa pasta qualquer: HD externo, Syncthing...). Nenhum servidor nosso no meio.
- 🔄 **Automático no PC e no Deck.** Sincroniza sozinho de tempos em tempos e **na hora em que você fecha o emulador**. Quando outro aparelho manda um save novo, os outros ficam sabendo em segundos.
- 🧠 **Esperto com conflitos.** Se você jogou em dois lugares, ele **pergunta** qual vale. Se cada lado mudou um arquivo diferente, junta os dois sozinho.
- 🕰️ **Máquina do tempo.** Guarda as **10 últimas versões** de cada jogo na nuvem, mais as que você marcar "para sempre" (com notas, tipo *"antes do chefe final"*). Voltar é um clique.
- 🛡️ **Cópia antes de trocar.** Antes de mexer num save, o app guarda o anterior no próprio aparelho.
- 🔎 **Acha os saves sozinho.** Procura emuladores e jogos do PC (com o banco aberto **Ludusavi Manifest**) e as pastas do **EmuDeck** no Steam Deck.
- ⚡ **Manda só o que mudou.** Saves grandes não sobem inteiros de novo.
- 🎮 **Feito para jogar.** Plugin no menu "…" do Steam Deck, notificações no Windows, tema claro e escuro, três idiomas.

## Emuladores na 0.14

Na aba do aparelho, use **Jogar também no emulador**. Escolha ou cole a pasta e confirme em **Ligar**. Repita no PC e no Deck. Feche o emulador e desative outras sincronizações dessa pasta primeiro.

- **3DS** — escolha a pasta `title/00040000` do Azahar ou Citra.
- **Switch** — envie uma partida pelo console e escolha a pasta do Eden. Confira o usuário e o perfil antes de confirmar. Saves do aparelho ficam na nuvem.
- **RetroArch** — escolha uma pasta para saves e outra para states. Use a mesma organização por core em todos os aparelhos.
- **Cartão R4** — escolha a pasta de destino. Se quiser, separe Pokémon. Nomes repetidos ou sem correspondência precisam de ligação manual.

Em **Jogos**, confira primeiro os alertas. A comparação mostra as duas versões lado a lado. Use **Mais ações** para consultar caminhos, versões e opções.

## Novidades da 0.13 beta

- **Uma aba para cada aparelho.** 3DS, Switch, Cartão R4 e RetroArch (rede) saíram das Configurações e ganharam abas próprias. O "Espaço usado" começa fechado.
- **Steam Deck igual ao Windows.** As mesmas abas (inclusive Aparelhos), e o serviço do Deck agora liga o servidor da rede de casa para o 3DS, o Switch e o RetroArch.
- **App do 3DS em .cia** corrigido para abrir pelo menu HOME.

## Novidades da 0.12 beta

- **Pokémon de DS**. Em conflitos e versões, compare treinador, tempo, insígnias e equipe nas gerações 4 e 5. Se as duas cópias internas reconhecidas falharem na conferência, o envio automático para. O app lê o arquivo sem tentar repará-lo.
- **Mais de uma partida**. Em **Saves deste jogo…**, crie uma partida vazia ou copie a atual. Feche o emulador antes de trocar. Cada aparelho escolhe sua partida e cada partida tem seu próprio histórico. 3DS, Switch e R4 usam o Principal.
- **Save states**. Em **Opções…**, escolha se quer sincronizar também os estados do emulador. Por padrão eles vão junto. Ao desligar, os arquivos atuais ficam onde estão. Para trocar de emulador ou sistema, prefira salvar dentro do jogo.
- **WebDAV**. Informe o endereço HTTPS da pasta, usuário e senha de aplicativo no próprio GameModeSync. Use o mesmo destino nos dois aparelhos. O teste de conexão verifica se o servidor respeita as condições de gravação para evitar sobrescrever outra atualização. Os jogos removidos vão para `GameModeSync/lixeira/`. A validação até aqui usou um servidor simulado.

## Recursos da 0.11 beta

- **Save menor que o esperado.** Se a nuvem tem mais de 64 KB e o save local ficou abaixo de um quarto desse tamanho, o envio automático para. Confira o conteúdo antes de escolher **Enviar mesmo assim**. Para jogos que encolhem normalmente, ajuste o aviso nas opções do jogo.
- **Conferir agora.** Em Configurações → Cópia de tudo, confira os pacotes da nuvem, as versões marcadas para sempre, os ZIPs automáticos e a leitura das cópias locais. O app avisa se encontrar problemas e deixa a decisão de restaurar com você.
- **Atividade.** Veja as transferências por dia, com origem, destino, tamanho e versão. Filtre por jogo ou escolha **Só problemas**.
- **Decky.** O menu destaca o último jogo aberto que o app reconheceu. Para voltar a uma versão anterior, feche o emulador, escolha a versão e confirme. O app guarda uma cópia antes de trocar.
- **Sem internet.** O automático tenta de novo quando a conexão volta. No Steam Deck, o serviço tenta enviar saves alterados antes da suspensão se conseguir confirmar que o emulador está fechado. Se faltar tempo, tenta de novo ao acordar.

## Recursos da 0.10 beta

- Em **Configurações → Cópia de tudo**, guarde os saves da nuvem em um ZIP. Inclua as versões marcadas para sempre ou o histórico inteiro. A cópia automática vem desligada. Para recuperar um jogo, feche o emulador e escolha **Voltar de um .zip**.
- **Espaço usado** mostra quanto cada jogo ocupa e quanto dá para liberar. Confira a previsão antes de limpar. A versão atual e as marcadas para sempre ficam protegidas.
- No Deck, procure jogos da Steam em bibliotecas internas ou no cartão SD, inclusive com Proton. Com o Decky e **Baixar ao abrir o jogo**, o app tenta baixar antes da partida. O lançamento continua enquanto isso. Se o jogo já abriu, feche-o e sincronize pelo menu.
- Para usar **Fulldex pela rede**, faça backup no aparelho e desligue a outra sincronização do Fulldex. No Windows, ligue o servidor da rede de casa, ative a opção e copie a configuração exibida para o `cloud.ini`. Guarde a senha em segredo.

<details>
<summary>Ver cópias e espaço usado no Windows e no app Linux</summary>

<img src="imagens/windows-copias.png" width="46%" alt="Cópias e espaço no Windows"> <img src="imagens/steamdeck-copias.png" width="46%" alt="Cópias e espaço no app Linux">

</details>

## 🧩 Aparelhos

| Aparelho | Como conversa com o GameModeSync | O que dá para fazer |
|---|---|---|
| 🖥️ **PC com Windows** | App `GameModeSync.exe`, baixado e atualizado pelo [GameModeHub](https://github.com/enzoleite78-svg/GameModeHub/releases/latest/download/GameModeHub.exe) | Tudo: jogos, emuladores, versões, conflitos, servidor da rede de casa |
| 🎮 **Steam Deck / Linux** | App com janela + **serviço que roda também no Modo Jogo** + **plugin do Decky** | Sincroniza sozinho, ao fechar o emulador e pelo menu "…" (Enviar agora / Baixar agora) |
| 🔺 **Nintendo 3DS** | App **GameModeSync do 3DS** pela rede de casa (saves exportados pelo **Checkpoint**) | O save vai **direto para a nuvem**; o Azahar/Citra do PC e do Deck baixam de lá. Para jogar no 3DS, você traz o mais novo pelo app |
| 🔴 **Nintendo Switch** | App **GameModeSync do Switch** pela rede de casa | O save vai **direto para a nuvem** ("Saves do Switch"). Para jogar, traz o mais novo e restaura pelo **JKSV** |
| 🕹️ **RetroArch** (Switch, celular, Deck...) | A própria **"Sincronização na nuvem"** do RetroArch (WebDAV) apontando para o GameModeSync | Saves e states vão para a nuvem a cada sincronização do RetroArch |
| 💾 **Cartão R4** (DS) | microSD no **leitor de cartão do PC** | Os saves vão sozinhos para a nuvem ao colocar o cartão. Na 0.14, escolha o destino e, se quiser, uma pasta separada para Pokémon. |
| 📱 **Android 11+** | [GameModeSync-Android.apk](https://github.com/enzoleite78-svg/GameModeSync/releases/latest/download/GameModeSync-Android.apk) · a partir da 0.15 | RetroArch e melonDS direto na nuvem |
| RG35XXSP | *em breve* | — |

## 🔁 Como funciona

```mermaid
flowchart LR
    PC["🖥️ PC (Windows)"] <--> NUVEM(("☁️ Seu Google Drive<br/>pasta GameModeHub/Saves"))
    DECK["🎮 Steam Deck"] <--> NUVEM
    PC <-. "rede de casa" .-> N3DS["🔺 3DS"]
    PC <-. "rede de casa" .-> NSW["🔴 Switch"]
    PC <-. "WebDAV" .-> RA["🕹️ RetroArch"]
    PC <-. "leitor de cartão" .-> R4["💾 Cartão R4"]
```

Cada jogo é uma pasta de saves. O GameModeSync compara **três lados** — o que está neste aparelho, o que está na nuvem e como estavam na última vez que ficaram iguais — e decide:

| Situação | O que o app faz |
|---|---|
| Só este aparelho mudou | **Envia** (vira uma versão nova na nuvem) |
| Só a nuvem mudou | **Baixa** (guarda antes uma cópia do save daqui) |
| Os dois mudaram, em arquivos diferentes | **Junta** os dois sozinho |
| Os dois mudaram o mesmo arquivo | **Pergunta** qual vale — nunca escolhe sozinho |
| O save daqui encolheu muito ou ficou em branco | **Não envia** e avisa (pode ser save corrompido) |

## 🛡️ Seus saves são sagrados

Regras que o app segue sempre, em todos os aparelhos:

1. **Nunca** envia uma pasta vazia nem um save "em branco" por cima de um save com conteúdo.
2. **Nunca** troca o save com o emulador aberto.
3. **Sempre** guarda o save anterior antes de trocar (no aparelho e na nuvem).
4. **Nunca** apaga um monte de saves de uma vez porque um aparelho pediu (cartão formatado, pasta trocada...).
5. Confere cada arquivo pelo **SHA-256** ao enviar e ao baixar.
6. Um aparelho com versão mais velha do app **para de sincronizar** até atualizar, para não estragar nada.

<p align="center"><img src="imagens/windows-detalhes.png" width="70%" alt="Detalhes de um jogo: versões, quem enviou, cópias" /></p>

## Android (celular)

Precisa do Android 11 ou mais novo. Atualize também o PC e o Deck para a mesma versão antes de usar a mesma nuvem: um aparelho com app antigo para de sincronizar.

1. Baixe **GameModeSync-Android.apk** [direto daqui](https://github.com/enzoleite78-svg/GameModeSync/releases/latest/download/GameModeSync-Android.apk). Abra o arquivo. Se o Android pedir, permita **Instalar apps desconhecidos** só para o navegador ou gerenciador usado. Você pode retirar essa permissão após a instalação.
2. Abra o GameModeSync, permita **Acesso a todos os arquivos** e volte. O app precisa ler e gravar as pastas escolhidas. O Android ainda bloqueia `Android/data`.
3. **Acesso ao uso** é opcional. O app consulta os eventos locais para esperar o emulador sair de primeiro plano há pelo menos dois minutos. Isso é uma estimativa. Encerre o jogo pelo emulador. Sem a permissão, confirme que fechou os emuladores a cada sincronização manual. Se o Android disser **"Acesso negado ao app"** (configuração restrita), abra Configurações → Apps → GameModeSync, toque nos três pontinhos ⋮ → **Permitir configurações restritas** e tente de novo.
4. Escolha uma pasta separada dos saves, WebDAV com HTTPS ou Google Drive quando disponível na compilação. Uma pasta só no celular não troca arquivos com outros aparelhos sozinha. Salve o nome do aparelho.
5. **Antes de ligar**, faça uma cópia dos saves, feche os emuladores e desligue qualquer outra sincronização das mesmas pastas, inclusive a do RetroArch. Em **Emuladores**, confira cada caminho e toque em **Ligar**. O app compara os arquivos na hora. Se houver conflito, abra **Jogos** e compare os lados. **Guardar os dois** traz a nuvem e conserva o save local numa cópia separada.

### RetroArch

Em **Emuladores → RetroArch**, crie as pastas sugeridas. No RetroArch, vá a **Configurações → Diretório** e aponte **Arquivos de jogo salvo** para `/storage/emulated/0/RetroArch/saves` e **Estados de jogo** para `/storage/emulated/0/RetroArch/states`. Salve a configuração. Alterar o caminho não migra as partidas antigas. Confira a cópia antes de jogar e mantenha a mesma organização por core nos aparelhos.

Em **Configurações → Salvamento**, ajuste o intervalo de gravação automática de SaveRAM para 10 segundos quando o core permitir. O Android pode encerrar o RetroArch antes da gravação. Ligue saves e states separadamente no GameModeSync. [Diretórios no RetroArch](https://docs.libretro.com/guides/change-directories/) · [SaveRAM](https://docs.libretro.com/library/piece/).

### DS com melonDS

Primeiro, escolha o destino de DS na aba **Cartão R4** do PC ou Deck. No melonDS, configure uma pasta pública exclusiva para saves `.sav`, por exemplo `/storage/emulated/0/melonDS`. Escolha essa mesma pasta em **Emuladores → melonDS**. Os nomes precisam coincidir. Se houver destino Pokémon separado, use outra pasta exclusiva para ele. O vínculo inclui a pasta inteira e não separa jogos misturados. Não coloque ROMs nela. DraStic e conversão de `.dsv` ficam para depois.

Em **Configurações**, ligue o automático e permita notificações para ver os avisos. O intervalo mínimo é 15 minutos, com rede e sujeito à bateria e ao agendamento do Android. Para sincronizar já, use **Sincronizar tudo** ou adicione o bloco **Sincronizar saves** ao painel rápido. **Procurar atualização** abre o APK no navegador. A instalação é manual.

## ⬇ Instalar

**Windows:** pelo [**GameModeHub**](https://github.com/enzoleite78-svg/GameModeHub/releases/latest/download/GameModeHub.exe). **Steam Deck, Android, 3DS e Switch:** na página de [**lançamentos**](https://github.com/enzoleite78-svg/GameModeSync/releases/latest).

<details open>
<summary><b>🖥️ Windows</b></summary>

1. Baixe o [**GameModeHub**](https://github.com/enzoleite78-svg/GameModeHub/releases/latest/download/GameModeHub.exe), abra e escolha o **GameModeSync** (o Windows pode avisar por ser um programa novo).
2. Em **Configurações → Onde guardar**, entre no **Google Drive**.
3. Clique em **🔍 Procurar jogos neste PC** ou **+ Adicionar jogo**.

O próprio app avisa quando tem versão nova, e o GameModeHub faz a troca.

**Já usa a 0.16.0 ou uma versão anterior?** Ela não avisa mais das versões novas. Baixe o GameModeHub uma vez e atualize por ele: seus saves e configurações continuam os mesmos.
</details>

<details open>
<summary><b>🎮 Steam Deck (SteamOS / Linux)</b></summary>

1. No **Modo Desktop**, baixe o `GameModeSync-SteamDeck.tar.gz` e extraia.
2. Dentro da pasta: botão direito → **Abrir terminal aqui** → digite `bash instalar.sh`.
3. Abra o **GameModeSync** pelo menu de aplicativos e entre no Google Drive com a **mesma conta** do PC.
4. Os jogos que vieram do PC aparecem como *"não está neste aparelho"*: clique em **Ligar a uma pasta deste aparelho** e escolha a pasta sugerida (★).

A instalação cria o atalho no menu e um serviço do usuário que deixa o GameModeSync rodando **também no Modo Jogo**. Não pede senha de administrador.

**Plugin do Decky:** Decky → Configurações → Desenvolvedor → **Instalar plugin de um ZIP** → `GameModeSync-Decky.zip`. Depois é só apertar **"…"** no Modo Jogo.
</details>

<details open>
<summary><b>🔺 Nintendo 3DS e 🔴 Nintendo Switch</b></summary>

**GameModeSync 3DS 0.9 e Switch 0.3** encontram o PC na rede e indicam se o save mudou aqui, está igual, tem novidade na nuvem ou nunca foi enviado. No Switch, o envio em lote pula os iguais. No 3DS, escolha o backup do Checkpoint. A volta cria uma pasta nova.

<p><img src="imagens/3ds-jogos.jpg" width="31%" alt="Lista do 3DS no Azahar"> <img src="imagens/3ds-envio.jpg" width="31%" alt="Envio no Azahar"> <img src="imagens/3ds-volta.jpg" width="31%" alt="Volta ao Checkpoint no Azahar"></p>

Capturas do 3DS no Azahar com saves fictícios.

| Aparelho | Arquivo | Como instalar |
|---|---|---|
| 🔺 3DS (ícone no menu HOME) | [⬇ `GameModeSync-3DS.cia`](https://github.com/enzoleite78-svg/GameModeSync/releases/latest/download/GameModeSync-3DS.cia) | Copie para o cartão SD e instale com o **FBI** |
| 🔺 3DS (Homebrew Launcher) | [⬇ `GameModeSync-3DS.3dsx`](https://github.com/enzoleite78-svg/GameModeSync/releases/latest/download/GameModeSync-3DS.3dsx) | Copie para `sdmc:/3ds/` |
| 🔴 Switch | [⬇ `GameModeSync-Switch.nro`](https://github.com/enzoleite78-svg/GameModeSync/releases/latest/download/GameModeSync-Switch.nro) | Copie para `sdmc:/switch/` e abra pelo Homebrew Menu |

Precisa de um aparelho desbloqueado (homebrew). Se você tinha o app antigo **GameModeHub** no 3DS ou no Switch, instale o novo por cima e pareie de novo uma vez (o tema e o endereço do PC vêm junto). Os saves do 3DS saem pelo **Checkpoint**; os do Switch voltam pelo **JKSV**.

1. No PC ou no Deck: abra a aba **3DS** (ou **Switch**) → **Ligar o servidor da rede de casa**.
2. No aparelho, abra o app **GameModeSync** (do 3DS ou do Switch) e pareie com o **código de 6 números** que aparece no PC.
3. Mande o save pelo app: ele vai direto para a nuvem. Para jogar no aparelho, traga o mais novo pelo mesmo app.
</details>

<details>
<summary><b>🕹️ RetroArch</b></summary>

No PC ou no Deck, abra a aba **RetroArch (rede)** e marque **Ligar o RetroArch pela rede**. No RetroArch do aparelho: **Configurações → Sincronização na nuvem → WebDAV**, com o endereço, usuário e senha que o PC mostra.
</details>

<details>
<summary><b>💾 Cartão R4</b></summary>

Coloque o microSD do R4 no leitor do PC: os saves vão sozinhos para a nuvem. Na aba **Cartão R4**, escolha a pasta de saves do emulador na 0.14. Na 0.13, use os destinos Pokémon Fulldex e melonDS. Para jogar no 3DS com o save do PC: **Saves do cartão R4… → Trazer para o cartão**.
</details>

## 🎯 Emuladores que ele conhece

RetroArch · Cemu (Wii U) · Dolphin (GameCube e Wii) · PCSX2 (PS2) · DuckStation (PS1) · PPSSPP (PSP) · RPCS3 (PS3) · Vita3K (PS Vita) · Azahar / Lime3DS / Citra (3DS) · Eden / Ryujinx (Switch) — e **milhares de jogos de PC** pelo Ludusavi Manifest. No Steam Deck também **melonDS** (DS) e **xemu** (Xbox), nas pastas do EmuDeck, Flatpak e AppImage. No PC, o **melonDS** e o **Pokémon Fulldex** entram pelo cartão R4. Qualquer outra pasta também pode ser adicionada à mão.

## 🔒 Privacidade

- Pede ao Google só a permissão **`drive.file`**: o app enxerga **apenas** a pasta que ele mesmo cria no seu Drive.
- **Nada** vai para servidores do desenvolvedor. Sem propaganda, sem rastreamento, sem estatísticas.
- O login fica só no seu aparelho, cifrado.

Política completa: [PRIVACIDADE.md](PRIVACIDADE.md).

## 🛠️ Para quem programa

| Pasta | O que é |
|---|---|
| `Core/` | O motor (`net10.0`, sem tela): nuvem, comparação de três lados, versões, pontes do 3DS/Switch/RetroArch/R4, núcleo sem tela do Linux |
| `Ui/` + `App/` | O app do Windows (WPF) |
| `Linux/` | O app do Steam Deck/Linux (Avalonia) e o instalador do serviço |
| `Android/` | Celular Android 11+ com .NET 10, telas nativas e o mesmo Core |
| `Decky/` | O plugin do Decky Loader (React + Python) |
| `Testes/` | Mais de 230 testes automáticos (`dotnet run -c Release`) |

```bash
# Windows
dotnet publish App/GameModeSync.csproj -c Release -o saida
# Steam Deck / Linux
dotnet publish Linux/GameModeSync.Linux.csproj -c Release -r linux-x64 -o saida-linux
# Plugin do Decky
cd Decky && npm install && npm run build
```

Para o login do Google é preciso um cliente OAuth próprio ("App para computador") em `%LOCALAPPDATA%\gmhb\google-oauth.json` ou na variável `GMS_GOOGLE_CHAVE` — ele **nunca** vai para o repositório.

## 💚 Créditos

O leitor de Pokémon é próprio. Referências sobre [saves da geração 4](https://bulbapedia.bulbagarden.net/wiki/Save_data_structure_in_Generation_IV), [dados da equipe](https://bulbapedia.bulbagarden.net/wiki/Pok%C3%A9mon_data_structure_(Generation_IV)), [rodapé da geração 5](https://projectpokemon.org/home/forums/topic/10422-save-research-bw/), [tamanhos dos blocos](https://github.com/kwsch/PKHeX/tree/master/PKHeX.Core/Saves/Access) e [nomes das espécies](https://github.com/PokeAPI/pokeapi/blob/master/data/v2/csv/pokemon_species_names.csv).

- **[Ludusavi Manifest](https://github.com/mtkennerly/ludusavi-manifest)** — de Matthew T. Kennerly ([mtkennerly](https://github.com/mtkennerly)), licença MIT. O banco aberto com as pastas de saves de milhares de jogos de PC. Muito obrigado!
- **[Avalonia](https://avaloniaui.net/)** (MIT) — a janela do app no Linux.
- **[Decky Loader](https://github.com/SteamDeckHomebrew/decky-loader)** — os plugins no menu do Steam Deck.
- Feito para funcionar junto com o **Checkpoint** e o **JKSV** (3DS e Switch), o **Pokémon Fulldex** e o **EmuDeck**.

---

<div align="center">

**GameModeSync** é um projeto de **e_Almeida25**, irmão do [GameModeHub](https://github.com/enzoleite78-svg/GameModeHub-Desktop) — mas funciona sozinho.<br/>
Código escrito do zero, com ajuda de IA. Em beta: teste com calma e conte o que achou! 🎮

</div>
