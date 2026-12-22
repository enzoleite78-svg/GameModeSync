# Política de Privacidade — GameModeSync

*Última atualização: 18 de dezembro de 2026*

O **GameModeSync** é um programa gratuito e de código aberto (projeto irmão do GameModeHub) que guarda uma cópia dos saves (jogos salvos) dos seus jogos e emuladores na **sua própria conta do Google Drive** e mantém esses saves iguais entre os seus aparelhos.

## O que o GameModeSync acessa
- Ele pede ao Google **só** a permissão `drive.file`. Com ela, o programa enxerga e mexe **apenas nos arquivos e pastas que ele mesmo criou** no seu Drive (a pasta `GameModeHub`; nas versões até a 0.15, `GameModeSync`). Ele **não** consegue ver, ler nem apagar nenhum outro arquivo seu.
- Ele lê o nome e o e-mail da conta Google só para mostrar na tela do programa qual conta está conectada.
- No computador ou no Steam Deck, ele lê e escreve só nas pastas de saves que **você** escolheu.

## Android

O acesso a todos os arquivos permite navegar pelas pastas públicas e ler e gravar os saves e a pasta de nuvem escolhidos. O acesso ao uso é opcional e serve apenas para estimar se RetroArch ou melonDS estão abertos. Os eventos de uso não são gravados nem enviados. O automático precisa dessa permissão. As notificações podem mostrar o nome do jogo.

O celular guarda os mesmos tipos de dados do PC, incluindo configurações, histórico e cópias locais na área privada do app. As credenciais ficam cifradas com uma chave do Android Keystore. Limpar os dados ou desinstalar apaga essas cópias privadas. A pasta de saves escolhida e a nuvem são independentes.

## O que é guardado e onde
- Os saves ficam nos aparelhos e no destino escolhido (pasta, Google Drive ou WebDAV). O destino também recebe as versões, os nomes dos aparelhos, os caminhos vinculados e os metadados de sincronização.
- O acesso à sua conta (o "token" do Google) fica **só no seu aparelho**, cifrado pelo Windows para o seu usuário (no Steam Deck/Linux: cifrado num arquivo que só o seu usuário consegue ler).
- Os saves vão apenas para o destino escolhido. A consulta de atualizações acessa o GitHub. Não há propaganda, rastreamento nem estatísticas de uso.

## Compartilhamento
Os seus dados não são vendidos, compartilhados nem transferidos para ninguém. O uso das informações recebidas das APIs do Google segue a [Política de dados do usuário dos serviços de API do Google](https://developers.google.com/terms/api-services-user-data-policy), incluindo os requisitos de Uso Limitado.

## Como apagar
- **Sair do Google** no programa apaga o acesso guardado no computador. Você também pode tirar o acesso em <https://myaccount.google.com/permissions>.
- Para apagar os saves da nuvem, use "Excluir da nuvem" no programa ou apague a pasta `GameModeHub/Saves` do seu Google Drive.

## Contato
Dúvidas ou pedidos: abra uma *issue* em <https://github.com/enzoleite78-svg/GameModeSync/issues>.

---

# Privacy Policy — GameModeSync (English summary)

GameModeSync is a free, open-source program (a sister project of GameModeHub) that keeps your game saves in **your own Google Drive** and in sync across your devices. It requests only the `drive.file` scope, so it can only see and change the files and folders it created itself (the `GameModeHub` folder; `GameModeSync` up to 0.15). It reads your account name and e-mail only to show which account is connected. Your access token is stored only on your device, encrypted by Windows (on Steam Deck/Linux, in an encrypted file only your user can read). Saves go to your chosen storage (Drive, WebDAV or a folder). Update checks contact GitHub. Android uses all-files access for folder selection and sync, and optional usage access only to detect open emulators. Usage events stay on the phone. Credentials are encrypted using Android Keystore. There are no ads, tracking or analytics. GameModeSync's use and transfer of information received from Google APIs adheres to the [Google API Services User Data Policy](https://developers.google.com/terms/api-services-user-data-policy), including the Limited Use requirements. You can revoke access at <https://myaccount.google.com/permissions> and delete the `GameModeHub/Saves` folder from your Drive at any time. Contact: <https://github.com/enzoleite78-svg/GameModeSync/issues>.
