# Política de Privacidade — GameModeSync

*Última atualização: 16 de dezembro de 2026*

O **GameModeSync** é um programa gratuito e de código aberto (projeto irmão do GameModeHub) que guarda uma cópia dos saves (jogos salvos) dos seus jogos e emuladores na **sua própria conta do Google Drive** e mantém esses saves iguais entre os seus aparelhos.

## O que o GameModeSync acessa
- Ele pede ao Google **só** a permissão `drive.file`. Com ela, o programa enxerga e mexe **apenas nos arquivos e pastas que ele mesmo criou** no seu Drive (a pasta `GameModeSync`). Ele **não** consegue ver, ler nem apagar nenhum outro arquivo seu.
- Ele lê o nome e o e-mail da conta Google só para mostrar na tela do programa qual conta está conectada.
- No computador ou no Steam Deck, ele lê e escreve só nas pastas de saves que **você** escolheu.

## O que é guardado e onde
- Os seus saves ficam **na sua conta do Google Drive**, dentro da pasta `GameModeSync`, e nas pastas do seu próprio computador.
- O acesso à sua conta (o "token" do Google) fica **só no seu computador**, cifrado pelo Windows para o seu usuário (no Steam Deck/Linux: cifrado num arquivo que só o seu usuário consegue ler).
- **Nenhum dado é enviado para servidores do desenvolvedor nem de terceiros.** O programa fala só com o Google Drive. Não há propaganda, rastreamento nem estatísticas de uso.

## Compartilhamento
Os seus dados não são vendidos, compartilhados nem transferidos para ninguém. O uso das informações recebidas das APIs do Google segue a [Política de dados do usuário dos serviços de API do Google](https://developers.google.com/terms/api-services-user-data-policy), incluindo os requisitos de Uso Limitado.

## Como apagar
- **Sair do Google** no programa apaga o acesso guardado no computador. Você também pode tirar o acesso em <https://myaccount.google.com/permissions>.
- Para apagar os saves da nuvem, use "Excluir da nuvem" no programa ou apague a pasta `GameModeSync` do seu Google Drive.

## Contato
Dúvidas ou pedidos: abra uma *issue* em <https://github.com/enzoleite78-svg/GameModeSync/issues>.

---

# Privacy Policy — GameModeSync (English summary)

GameModeSync is a free, open-source program (a sister project of GameModeHub) that keeps your game saves in **your own Google Drive** and in sync across your devices. It requests only the `drive.file` scope, so it can only see and change the files and folders it created itself (the `GameModeSync` folder). It reads your account name and e-mail only to show which account is connected. Your access token is stored only on your device, encrypted by Windows (on Steam Deck/Linux, in an encrypted file only your user can read). **No data is sent to the developer or to any third party**; there are no ads, tracking or analytics. GameModeSync's use and transfer of information received from Google APIs adheres to the [Google API Services User Data Policy](https://developers.google.com/terms/api-services-user-data-policy), including the Limited Use requirements. You can revoke access at <https://myaccount.google.com/permissions> and delete the `GameModeSync` folder from your Drive at any time. Contact: <https://github.com/enzoleite78-svg/GameModeSync/issues>.
