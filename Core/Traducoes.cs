// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Traducoes.cs
//  As TRADUÇÕES do GameModeSync: A("português", "English", "Español"). O português é exatamente o texto usado em
//  L.T/L.F no código (com as mesmas marcas {0}, {1}...). Texto novo no código = linha nova aqui (o teste [10] confere).
// ======================================================================================================
namespace GameModeSync
{
    public static partial class Traducoes
    {
        static Traducoes()
        {
            // 0.16.2 (trocar de registro a pedido do GameModeLauncher)
            A("Pedido de troca inválido. Nada mudou.", "Invalid switch request. Nothing changed.", "Solicitud de cambio no válida. No cambió nada.");
            A("Atualize o GameModeSync antes de trocar. Nada mudou.", "Update GameModeSync before switching. Nothing changed.", "Actualiza GameModeSync antes de cambiar. No cambió nada.");
            A("Este jogo usa perfis de save. Troque pelo próprio GameModeSync.", "This game uses save profiles. Switch it in GameModeSync itself.", "Este juego usa perfiles de partida. Cámbialo en el propio GameModeSync.");
            A("Esse registro é usado por outro aparelho ou emulador (3DS, Switch, RetroArch, R4 ou Fulldex). Troque pelo próprio GameModeSync.", "That entry is used by another device or emulator (3DS, Switch, RetroArch, R4 or Fulldex). Switch it in GameModeSync itself.", "Ese registro lo usa otro dispositivo o emulador (3DS, Switch, RetroArch, R4 o Fulldex). Cámbialo en el propio GameModeSync.");
            A("Esse registro já está ligado a outra pasta deste aparelho.", "That entry is already linked to another folder on this device.", "Ese registro ya está vinculado a otra carpeta de este dispositivo.");
            A("Já existe um registro \"{0}\" na nuvem. Escolha ele na lista ou use outro nome.", "There is already an entry \"{0}\" in the cloud. Pick it from the list or use another name.", "Ya existe un registro \"{0}\" en la nube. Elígelo en la lista o usa otro nombre.");
            A("A pasta de saves deste jogo não pode ser usada agora. Confira no GameModeSync.", "This game's save folder can't be used right now. Check it in GameModeSync.", "La carpeta de partidas de este juego no se puede usar ahora. Revísala en GameModeSync.");
            A("Feche o {0} antes de trocar. Nada mudou.", "Close {0} before switching. Nothing changed.", "Cierra {0} antes de cambiar. No cambió nada.");
            A("A pasta {0} passou do registro {1} para \"{2}\" ({3}). Nada foi apagado.", "Folder {0} moved from entry {1} to \"{2}\" ({3}). Nothing was deleted.", "La carpeta {0} pasó del registro {1} a \"{2}\" ({3}). No se borró nada.");
            A("Não consegui trocar agora. Nada mudou: o jogo continua no registro de antes.", "Couldn't switch right now. Nothing changed: the game stays on its previous entry.", "No se pudo cambiar ahora. No cambió nada: el juego sigue en el registro anterior.");
            A("Agora os saves ficam em \"{0}\".", "Saves are now kept in \"{0}\".", "Ahora las partidas se guardan en \"{0}\".");
            A("Agora os saves ficam em \"{0}\", mas os daqui são diferentes dos da nuvem. Abra o GameModeSync e escolha qual fica.", "Saves are now kept in \"{0}\", but the ones here differ from the cloud. Open GameModeSync and choose which one stays.", "Ahora las partidas se guardan en \"{0}\", pero las de aquí son distintas de las de la nube. Abre GameModeSync y elige cuál se queda.");
            A("Agora os saves ficam em \"{0}\", mas ainda não sincronizou. Confira no GameModeSync.", "Saves are now kept in \"{0}\", but they haven't synced yet. Check GameModeSync.", "Ahora las partidas se guardan en \"{0}\", pero aún no se sincronizó. Revisa GameModeSync.");
            A("O pedido de troca demorou demais e foi cancelado. Peça de novo.", "The switch request took too long and was cancelled. Ask again.", "La solicitud de cambio tardó demasiado y se canceló. Pídela de nuevo.");
            A("Não consegui terminar a troca. Confira no GameModeSync.", "Couldn't finish the switch. Check GameModeSync.", "No se pudo terminar el cambio. Revisa GameModeSync.");
            A("O GameModeSync aberto é de outra versão. Feche ele (ícone perto do relógio, Sair) e tente de novo.", "The running GameModeSync is a different version. Close it (icon near the clock, Exit) and try again.", "El GameModeSync abierto es de otra versión. Ciérralo (icono junto al reloj, Salir) e inténtalo de nuevo.");
            A("O GameModeSync ainda não está conectado à nuvem. Abra ele e confira.", "GameModeSync isn't connected to the cloud yet. Open it and check.", "GameModeSync aún no está conectado a la nube. Ábrelo y revísalo.");
            A("Emulador", "Emulator", "Emulador");
            A("Acesso a todos os arquivos", "All files access", "Acceso a todos los archivos");
            A("Para ler e gravar saves, permita o acesso e volte ao app. As pastas Android/data continuam bloqueadas.", "Allow access to read and write saves, then return to the app. Android/data remains blocked.", "Permite el acceso para leer y escribir partidas y vuelve a la app. Android/data sigue bloqueada.");
            A("Acesso ao uso", "Usage access", "Acceso de uso");
            A("Opcional. Permite esperar o emulador fechar. Sem isso, só há sincronização manual. O uso fica no celular.", "Optional. Lets us wait for the emulator to close. Otherwise only manual sync is available. Usage stays on the phone.", "Opcional. Permite esperar al cierre del emulador. Sin él solo hay sincronización manual. El uso queda en el móvil.");
            A("Continuar", "Continue", "Continuar");
            A("Google Drive em breve", "Google Drive coming soon", "Google Drive próximamente");
            A("Usar esta pasta", "Use this folder", "Usar esta carpeta");
            A("Não misture a nuvem e os saves na mesma pasta.", "Keep cloud storage and saves in separate folders.", "Usa carpetas separadas para la nube y las partidas.");
            A("Feche o RetroArch e o melonDS antes. Estão fechados?", "Close RetroArch and melonDS first. Are they closed?", "Cierra RetroArch y melonDS antes. ¿Están cerrados?");
            A("Vincule suas pastas na aba Emuladores.", "Link your folders on the Emulators tab.", "Vincula tus carpetas en Emuladores.");
            // 0.15.2 (celular)
            A("Feche o emulador antes. Está fechado?", "Close the emulator first. Is it closed?", "Cierra el emulador antes. ¿Está cerrado?");
            A("Carregando os jogos da nuvem…", "Loading games from the cloud…", "Cargando los juegos de la nube…");
            A("Ligue suas pastas na aba Emuladores ou escolha a pasta de um jogo da nuvem aqui embaixo.", "Link your folders on the Emulators tab or pick the folder of a cloud game below.", "Vincula tus carpetas en Emuladores o elige la carpeta de un juego de la nube aquí abajo.");
            A("Na nuvem, não neste aparelho ({0})", "In the cloud, not on this device ({0})", "En la nube, no en este dispositivo ({0})");
            A("Jogos dos outros aparelhos. Para jogar um deles aqui também, escolha a pasta de saves dele neste celular.", "Games from your other devices. To play one here too, pick its save folder on this phone.", "Juegos de tus otros dispositivos. Para jugar uno aquí también, elige su carpeta de partidas en este teléfono.");
            A("Escolher pasta neste aparelho…", "Choose folder on this device…", "Elegir carpeta en este dispositivo…");
            A("Outro app…", "Another app…", "Otra app…");
            A("Qual emulador usa esta pasta?", "Which emulator uses this folder?", "¿Qué emulador usa esta carpeta?");
            A("Ligar \"{0}\" a esta pasta?\n\n{1}\nEmulador: {2}\n{3}\n\n", "Link \"{0}\" to this folder?\n\n{1}\nEmulator: {2}\n{3}\n\n", "¿Vincular \"{0}\" a esta carpeta?\n\n{1}\nEmulador: {2}\n{3}\n\n");
            A("A pasta está vazia: o save da nuvem vem para ela.", "The folder is empty: the cloud save will be downloaded into it.", "La carpeta está vacía: la partida de la nube se descargará en ella.");
            A("A pasta já tem {0} arquivo(s). Se forem diferentes da nuvem, o app pergunta qual fica e faz uma cópia antes de trocar.", "The folder already has {0} file(s). If they differ from the cloud, the app asks which one stays and makes a copy before replacing.", "La carpeta ya tiene {0} archivo(s). Si son distintos de la nube, la app pregunta cuál se queda y hace una copia antes de reemplazar.");
            A("Desative outras sincronizações nesta pasta. Ligar?", "Turn off other sync apps for this folder. Link it?", "Desactiva otras sincronizaciones en esta carpeta. ¿Vincular?");
            A("Atenção: esta pasta tem {0} arquivo(s), {1} no total. Parece ter mais que saves (ROMs?). O app sincroniza a pasta INTEIRA.\n\nEscolha só a pasta onde o emulador grava os saves. Usar esta mesmo assim?", "Warning: this folder has {0} file(s), {1} in total. It seems to hold more than saves (ROMs?). The app syncs the WHOLE folder.\n\nPick only the folder where the emulator writes its saves. Use this one anyway?", "Atención: esta carpeta tiene {0} archivo(s), {1} en total. Parece tener más que partidas (¿ROMs?). La app sincroniza la carpeta ENTERA.\n\nElige solo la carpeta donde el emulador guarda las partidas. ¿Usar esta de todos modos?");
            // 0.15.3 (celular: jogo novo e opções)
            A("Adicionar jogo…", "Add game…", "Añadir juego…");
            A("Nome do jogo (como vai aparecer em todos os aparelhos)", "Game name (as it will appear on every device)", "Nombre del juego (como aparecerá en todos los dispositivos)");
            A("Já existe um jogo \"{0}\" na nuvem. Para usar o mesmo save dele, toque em \"Escolher pasta neste aparelho…\" no cartão dele. Criar outro jogo com o mesmo nome mesmo assim?", "There is already a game \"{0}\" in the cloud. To use its save, tap \"Choose folder on this device…\" on its card. Create another game with the same name anyway?", "Ya existe un juego \"{0}\" en la nube. Para usar su partida, toca \"Elegir carpeta en este dispositivo…\" en su tarjeta. ¿Crear otro juego con el mismo nombre de todos modos?");
            A("Criar \"{0}\" na nuvem com esta pasta?\n\n{1}\nEmulador: {2}\n{3} arquivo(s)\n\nO save deste celular vai para a nuvem e os outros aparelhos podem ligar o jogo depois. Desative outras sincronizações nesta pasta.", "Create \"{0}\" in the cloud with this folder?\n\n{1}\nEmulator: {2}\n{3} file(s)\n\nThis phone's save goes to the cloud and your other devices can link the game later. Turn off other sync apps for this folder.", "¿Crear \"{0}\" en la nube con esta carpeta?\n\n{1}\nEmulador: {2}\n{3} archivo(s)\n\nLa partida de este teléfono va a la nube y tus otros dispositivos pueden vincular el juego después. Desactiva otras sincronizaciones en esta carpeta.");
            A("Trocar a pasta de \"{0}\"?\n\nDe: {1}\nPara: {2}\n\nNada é apagado da pasta antiga. Se a pasta nova tiver saves diferentes da nuvem, o app pergunta qual fica.", "Change the folder of \"{0}\"?\n\nFrom: {1}\nTo: {2}\n\nNothing is deleted from the old folder. If the new folder has saves that differ from the cloud, the app asks which one stays.", "¿Cambiar la carpeta de \"{0}\"?\n\nDe: {1}\nA: {2}\n\nNo se borra nada de la carpeta antigua. Si la carpeta nueva tiene partidas distintas de la nube, la app pregunta cuál se queda.");
            A("Trocar emulador ({0})…", "Change emulator ({0})…", "Cambiar emulador ({0})…");
            A("Emulador: {0}", "Emulator: {0}", "Emulador: {0}");
            A("Renomear…", "Rename…", "Renombrar…");
            A("Novo nome (muda em todos os aparelhos)", "New name (changes on every device)", "Nuevo nombre (cambia en todos los dispositivos)");
            A("Desligar o automático deste jogo", "Turn off automatic sync for this game", "Desactivar la sincronización automática de este juego");
            A("Ligar o automático deste jogo", "Turn on automatic sync for this game", "Activar la sincronización automática de este juego");
            A("Automático desligado: este jogo só sincroniza quando você tocar.", "Automatic sync off: this game only syncs when you tap.", "Automático desactivado: este juego solo se sincroniza cuando toques.");
            A("Automático ligado.", "Automatic sync on.", "Automático activado.");
            A("Soltar \"{0}\" deste celular?\n\nNada é apagado: nem a pasta {1}, nem a nuvem. Os outros aparelhos continuam normalmente.", "Unlink \"{0}\" from this phone?\n\nNothing is deleted: not the folder {1}, not the cloud. Your other devices keep working normally.", "¿Desvincular \"{0}\" de este teléfono?\n\nNo se borra nada: ni la carpeta {1}, ni la nube. Los otros dispositivos siguen normalmente.");
            A("A pasta deste se muda na aba Emuladores.", "Change this folder on the Emulators tab.", "La carpeta de este se cambia en la pestaña Emuladores.");
            A("Aguarde: ainda trabalhando…", "Please wait: still working…", "Espera: todavía trabajando…");
            A("Na nuvem", "In the cloud", "En la nube");
            A("Minutos (mínimo 15)", "Minutes (minimum 15)", "Minutos (mínimo 15)");
            A("Copiar registro de erros", "Copy error log", "Copiar registro de errores");
            A("Registro copiado", "Log copied", "Registro copiado");
            A("Criar as pastas sugeridas", "Create suggested folders", "Crear las carpetas sugeridas");
            A("Em Configurações → Diretório, escolha estas pastas para arquivos de jogo salvo e estados de jogo. Em Salvamento, ajuste a gravação automática de SaveRAM para 10 s.", "In Settings → Directory, choose these folders for save files and save states. In Saving, set the SaveRAM autosave interval to 10 s.", "En Ajustes → Directorio, elige estas carpetas para partidas y estados. En Guardado, ajusta el autoguardado de SaveRAM a 10 s.");
            A("Escolha a pasta de destino na aba Cartão R4 do PC ou do Deck primeiro.", "First select a destination folder on the PC or Deck R4 card tab.", "Primero elige la carpeta de destino en la pestaña Tarjeta R4 del PC o Deck.");
            A("DraStic em breve. Use o melonDS.", "DraStic coming soon. Use melonDS.", "DraStic próximamente. Usa melonDS.");
            A("Escolha uma pasta exclusiva de saves .sav, separada das ROMs e dos arquivos .dsv.", "Choose a dedicated .sav folder, separate from ROMs and .dsv files.", "Elige una carpeta exclusiva de partidas .sav, separada de las ROM y los archivos .dsv.");
            A("Use pastas separadas para DS e Pokémon. O app sincroniza a pasta inteira.", "Use separate DS and Pokémon folders. The app syncs the entire folder.", "Usa carpetas separadas para DS y Pokémon. La app sincroniza toda la carpeta.");
            A("{0} em dia · {1} para conferir", "{0} up to date · {1} to review", "{0} al día · {1} por revisar");
            A("Sincronizar saves", "Sync saves", "Sincronizar partidas");
            A("Save enviado ✓", "Save uploaded ✓", "Partida enviada ✓");
            A("Save novo baixado", "New save downloaded", "Partida nueva descargada");
            A("Conflito em {0}. Abra para escolher.", "Conflict in {0}. Open to choose.", "Conflicto en {0}. Abre para elegir.");
            A("Esperando o emulador fechar", "Waiting for the emulator to close", "Esperando a que se cierre el emulador");
            A("A sincronização foi interrompida. Confira os saves e as cópias antes de continuar.", "Sync was interrupted. Check your saves and backups before continuing.", "Se interrumpió la sincronización. Revisa las partidas y copias antes de continuar.");
            A("Não foi possível agendar a sincronização.", "Could not schedule sync.", "No se pudo programar la sincronización.");
            A("Atualizando…", "Updating…", "Actualizando…");
            A("Ativar na rede de casa", "Enable on the home network", "Activar en la red doméstica");
            A("Uma conexão para 3DS, Switch, RetroArch e Fulldex.", "One connection for 3DS, Switch, RetroArch and Fulldex.", "Una conexión para 3DS, Switch, RetroArch y Fulldex.");
            A("O cartão só recebe dados quando você escolhe trazer um save de volta.", "The card is only written to when you choose to bring a save back.", "Solo se escribe en la tarjeta cuando decides traer una partida de vuelta.");
            A("No RetroArch, escolha WebDAV em Sincronização na nuvem.", "In RetroArch, select WebDAV under Cloud Sync.", "En RetroArch, elige WebDAV en Sincronización en la nube.");
            A("Precisa de atenção", "Needs attention", "Requiere atención");
            A("Neste aparelho", "On this device", "En este dispositivo");
            A("Só na nuvem", "Cloud only", "Solo en la nube");
            A("Mais ações", "More actions", "Más acciones");
            A("Recolher", "Collapse", "Contraer");
            A("Como conectar", "How to connect", "Cómo conectar");
            A("Idioma e tema", "Language and theme", "Idioma y tema");
            A("Sincronização pendente", "Sync pending", "Sincronización pendiente");
            A("Escolha uma pasta fora do cartão.", "Choose a folder outside the card.", "Elige una carpeta fuera de la tarjeta.");
            A("Esta pasta já está ligada a outro jogo.", "This folder is already linked to another game.", "Esta carpeta ya está vinculada a otro juego.");
            A("Escolha a pasta de destino.", "Choose the destination folder.", "Elige la carpeta de destino.");
            A("Ligar à mão", "Link manually", "Vincular manualmente");
            A("{0} save(s) ligados pelo nome.", "{0} save(s) linked by name.", "{0} partida(s) vinculadas por nombre.");
            A("{0} save(s) para ligar à mão na aba Cartão R4.", "{0} save(s) to link manually on the R4 card tab.", "{0} partida(s) para vincular manualmente en la pestaña Tarjeta R4.");
            A("Pokémon numa pasta separada", "Pokémon in a separate folder", "Pokémon en una carpeta separada");
            A("Ligar saves pelo nome", "Link saves by name", "Vincular partidas por nombre");
            A("Escolha a pasta do Eden, nand ou a do perfil.", "Choose the Eden, nand or profile folder.", "Elige la carpeta de Eden, nand o del perfil.");
            A("Nenhum perfil encontrado. Abra um jogo no Eden e confira a pasta.", "No profile found. Open a game in Eden and check the folder.", "No se encontró el perfil. Abre un juego en Eden y revisa la carpeta.");
            A("Envie um save de usuário pelo Switch primeiro.", "Send a user save from the Switch first.", "Primero envía una partida de usuario desde Switch.");
            A("Usuário do Switch", "Switch user", "Usuario de Switch");
            A("Perfil do Eden", "Eden profile", "Perfil de Eden");
            A("Escolha o perfil do Eden na aba Switch.", "Choose your Eden profile on the Switch tab.", "Elige tu perfil de Eden en la pestaña Switch.");
            A("Usuário do Switch inválido.", "Invalid Switch user.", "Usuario de Switch no válido.");
            A("{0} nos dois  ·  {1} só no Switch  ·  {2} só no Eden", "{0} on both  ·  {1} Switch only  ·  {2} Eden only", "{0} en ambos  ·  {1} solo en Switch  ·  {2} solo en Eden");
            A("{0} jogo(s) com save do aparelho ficaram só na nuvem.", "{0} game(s) with device saves stayed in the cloud only.", "{0} juego(s) con guardado de dispositivo quedaron solo en la nube.");
            A("No RetroArch, use a mesma opção de organizar por core para saves e states em todos os aparelhos. Confira em Configurações → Diretórios.", "In RetroArch, match the sort by core settings for saves and states on all devices. Check Settings → Directory.", "En RetroArch, usa la misma organización por núcleo para partidas y estados en todos los dispositivos. Consulta Ajustes → Directorios.");
            A("Pasta de saves do RetroArch", "RetroArch save folder", "Carpeta de partidas de RetroArch");
            A("Pasta de states do RetroArch", "RetroArch state folder", "Carpeta de estados de RetroArch");
            A("Só um dos lados usa subpastas. Confira a organização por core. Ligar mesmo assim?", "Only one side uses subfolders. Check sorting by core. Link anyway?", "Solo un lado usa subcarpetas. Revisa la organización por núcleo. ¿Vincular de todos modos?");
            A("Jogar também no emulador", "Play on an emulator too", "Jugar también en el emulador");
            A("Escolha a pasta sdmc/Nintendo 3DS/<números>/<números>/title/00040000 do Azahar.", "Choose the sdmc/Nintendo 3DS/<numbers>/<numbers>/title/00040000 folder in Azahar.", "Elige la carpeta sdmc/Nintendo 3DS/<números>/<números>/title/00040000 de Azahar.");
            A("Desligar a pasta neste aparelho? Os saves serão mantidos.", "Unlink this folder on this device? Saves will be kept.", "¿Desvincular esta carpeta en este dispositivo? Se conservarán las partidas.");
            A("O jogo será criado na nuvem ao ligar.", "The game will be created in the cloud when linked.", "El juego se creará en la nube al vincularlo.");
            A("A pasta não termina em title/00040000. Ligar mesmo assim?", "The folder does not end in title/00040000. Link anyway?", "La carpeta no termina en title/00040000. ¿Vincular de todos modos?");
            A("Desative outras sincronizações nesta pasta. Se os saves forem diferentes, o app pergunta qual fica e faz uma cópia antes de trocar. Ligar?", "Turn off other sync tools for this folder. If saves differ, the app asks which to keep and backs up before replacing. Link?", "Desactiva otras sincronizaciones en esta carpeta. Si las partidas difieren, la aplicación pregunta cuál conservar y hace una copia antes de reemplazar. ¿Vincular?");
            A("Não avisar quando o save diminuir", "Do not warn when this save shrinks", "No avisar cuando la partida disminuya");
            A("O save daqui ficou muito menor que o da nuvem ({0} → {1}). Confira antes de enviar.", "The local save is much smaller than the cloud save ({0} → {1}). Check before uploading.", "La partida local es mucho menor que la de la nube ({0} → {1}). Revisa antes de enviar.");
            A("Última conferência: {0} • {1}", "Last check: {0} • {1}", "Última comprobación: {0} • {1}");
            A("{0} problema(s)", "{0} issue(s)", "{0} problema(s)");
            A("Tudo certo", "All good", "Todo correcto");
            A("Falta um pacote de {0} na nuvem (versão {1}).", "Missing cloud package for {0} (version {1}).", "Falta un paquete de {0} en la nube (versión {1}).");
            A("A versão {0} para sempre de {1} falhou na conferência: {2}", "Pinned version {0} of {1} failed verification: {2}", "La versión fija {0} de {1} no pasó la comprobación: {2}");
            A("Falha ao conferir cópias: {0}", "Backup check failed: {0}", "Error al comprobar copias: {0}");
            A("Conferir agora", "Check now", "Comprobar ahora");
            A("Esperando internet", "Waiting for internet", "Esperando conexión");
            A("{0} save(s) enviado(s) depois que a internet voltou.", "{0} save(s) uploaded after reconnecting.", "{0} partida(s) enviada(s) al volver internet.");
            A("Hoje", "Today", "Hoy");
            A("Ontem", "Yesterday", "Ayer");
            A("Tudo", "All", "Todo");
            A("Só problemas", "Issues only", "Solo problemas");
            A("Nuvem", "Cloud", "Nube");
            A("{0} baixado de {1} → {2}, {3} (versão {4})", "{0} downloaded from {1} → {2}, {3} (version {4})", "{0} descargado de {1} → {2}, {3} (versión {4})");
            A("{0} enviado de {1} → {2}, {3} (versão {4})", "{0} uploaded from {1} → {2}, {3} (version {4})", "{0} enviado de {1} → {2}, {3} (versión {4})");
            A("O save de Pokémon parece corrompido. Confira antes de enviar.", "This Pokémon save appears damaged. Check it before uploading.", "La partida de Pokémon parece dañada. Revísala antes de enviar.");
            A("Treinador {0} • {1} • {2} insígnias", "Trainer {0} • {1} • {2} badges", "Entrenador {0} • {1} • {2} medallas");
            A("Neste aparelho • {0}", "This device • {0}", "Este dispositivo • {0}");
            A("Nuvem • {0}", "Cloud • {0}", "Nube • {0}");
            A("Principal", "Main", "Principal");
            A("Escolha um nome de save diferente, com até 48 caracteres.", "Choose a different save name, up to 48 characters.", "Elige otro nombre de partida de hasta 48 caracteres.");
            A("O Principal não pode ser removido ou renomeado.", "The main save cannot be removed or renamed.", "No se puede quitar ni renombrar la partida principal.");
            A("Confira o save atual antes de trocar.", "Check the current save before switching.", "Revisa la partida actual antes de cambiar.");
            A("Troque de save antes de remover o ativo.", "Switch saves before removing the active one.", "Cambia de partida antes de quitar la activa.");
            A("Saves deste jogo…", "Saves for this game…", "Partidas de este juego…");
            A("Nome do save", "Save name", "Nombre de partida");
            A("Copiar o atual", "Copy current", "Copiar actual");
            A("Criar vazio", "Create empty", "Crear vacía");
            A("Trocar save", "Switch save", "Cambiar partida");
            A("Guardar o save atual e trocar para {0}?", "Back up the current save and switch to {0}?", "¿Guardar la partida actual y cambiar a {0}?");
            A("Renomear", "Rename", "Renombrar");
            A("Mover {0} para a lixeira da nuvem?", "Move {0} to cloud trash?", "¿Mover {0} a la papelera de la nube?");
            A("Inclui save states", "Includes save states", "Incluye estados guardados");
            A("Save states • sincronizar junto", "Sync save states too", "Sincronizar también los estados guardados");
            A("Save state de outro emulador/versão pode não abrir. O save normal está seguro.", "A state from another emulator or version may not load. Your normal save is safe.", "Un estado de otro emulador o versión puede no abrirse. La partida normal está segura.");
            A("O servidor WebDAV precisa de ETag forte e gravação condicional para proteger seus saves.", "WebDAV must support strong ETags and conditional writes to protect your saves.", "WebDAV necesita ETag fuerte y escritura condicional para proteger tus partidas.");
            A("Configure o WebDAV novamente.", "Set up WebDAV again.", "Vuelve a configurar WebDAV.");
            A("Informe o endereço HTTPS, usuário e senha de app.", "Enter the HTTPS URL, username and app password.", "Introduce la dirección HTTPS, el usuario y la contraseña de aplicación.");
            A("Endereço HTTPS", "HTTPS URL", "Dirección HTTPS");
            A("Usuário WebDAV", "WebDAV user", "Usuario WebDAV");
            A("Senha de app", "App password", "Contraseña de aplicación");
            A("Conectar WebDAV", "Connect WebDAV", "Conectar WebDAV");
            A("Ao trocar, os jogos deste aparelho serão desvinculados. Os saves serão preservados. Continuar?", "Switching will unlink games on this device. Saves will be preserved. Continue?", "El cambio desvinculará los juegos de este dispositivo. Se conservarán las partidas. ¿Continuar?");
            A("Cópia de tudo (.zip)", "Full backup (.zip)", "Copia completa (.zip)");
            A("Só a atual", "Current only", "Solo la actual");
            A("Atual e para sempre", "Current and pinned", "Actual y para siempre");
            A("Todas as versões", "All versions", "Todas las versiones");
            A("Última cópia: {0} • {1} • {2}", "Last backup: {0} • {1} • {2}", "Última copia: {0} • {1} • {2}");
            A("Guardar tudo num .zip…", "Save everything to a .zip…", "Guardar todo en un .zip…");
            A("Cópia automática", "Automatic backup", "Copia automática");
            A("Pasta de destino", "Destination folder", "Carpeta de destino");
            A("Intervalo em dias", "Interval in days", "Intervalo en días");
            A("Cópias a manter", "Copies to keep", "Copias a conservar");
            A("Confira o intervalo e a quantidade de cópias.", "Check interval and number of backups.", "Revisa el intervalo y la cantidad de copias.");
            A("{0} jogos • {1} • {2} erros", "{0} games • {1} • {2} errors", "{0} juegos • {1} • {2} errores");
            A("Escolha uma pasta fora dos saves e dos dados do aplicativo.", "Choose a folder outside saves and app data.", "Elige una carpeta fuera de los datos y partidas.");
            A("Espaço livre insuficiente.", "Not enough free space.", "Espacio libre insuficiente.");
            A("Feche o emulador, faça backup e copie o conteúdo de jogos/<jogo>/atual ou vN para a pasta de saves. Confira os hashes no manifesto.json.", "Close the emulator, back up and copy jogos/<game>/atual or vN contents to the save folder. Check hashes in manifesto.json.", "Cierra el emulador, haz una copia y copia el contenido de jogos/<juego>/atual o vN a la carpeta de partidas. Verifica los hashes en manifesto.json.");
            A("Voltar de um .zip…", "Restore from a .zip…", "Restaurar desde un .zip…");
            A("Fazer backup, restaurar aqui e enviar como versão nova?", "Back up, restore here and upload as a new version?", "¿Hacer una copia, restaurar aquí y subir como versión nueva?");
            A("Restaurar na nuvem, criando o jogo se necessário?", "Restore in the cloud, creating the game if needed?", "¿Restaurar en la nube y crear el juego si es necesario?");
            A("Espaço usado", "Storage used", "Espacio usado");
            A("{0} livres", "{0} free", "{0} libres");
            A("Limpar versões antigas…", "Clean up old versions…", "Limpiar versiones antiguas…");
            A("Remover versões {0} e liberar {1} em pacotes? Não dá para desfazer.", "Remove versions {0} and free {1} in packages? This cannot be undone.", "¿Eliminar versiones {0} y liberar {1} en paquetes? No se puede deshacer.");
            A("Versões antigas removidas de {0}.", "Old versions removed from {0}.", "Versiones antiguas eliminadas de {0}.");
            A("Nuvem {0} • atual {1} • antigas {2} • para sempre {3} • outros {4} • aparelho {5} • cópias {6}", "Cloud {0} • current {1} • old {2} • pinned {3} • other {4} • device {5} • backups {6}", "Nube {0} • actual {1} • antiguas {2} • fijadas {3} • otros {4} • dispositivo {5} • copias {6}");
            A("Baixar ao abrir o jogo", "Download on launch", "Descargar al abrir el juego");
            A("O save mudou durante o download. Confira antes de continuar.", "The save changed during download. Check before continuing.", "La partida cambió durante la descarga. Revisa antes de continuar.");
            A("{0}: a nuvem tem um save mais novo. Feche e abra de novo.", "{0}: the cloud has a newer save. Close and reopen.", "{0}: hay una partida más nueva en la nube. Cierra y vuelve a abrir.");
            A("Procurar jogos neste Deck", "Find games on this Deck", "Buscar juegos en este Deck");
            A("Desligue o Steam Cloud antes de sincronizar.", "Disable Steam Cloud before syncing.", "Desactiva Steam Cloud antes de sincronizar.");
            A("Ligar ao da nuvem", "Link to cloud game", "Vincular al de la nube");
            A("Fez backup e desligou outros sincronizadores desta pasta?", "Did you back up and disable other sync services for this folder?", "¿Hiciste una copia y desactivaste otros sincronizadores de esta carpeta?");
            A("Nenhum save novo encontrado.", "No new saves found.", "No se encontraron partidas nuevas.");
            A("Fulldex pela rede", "FullDex over the network", "FullDex por red");
            A("Antes de ligar, faça backup dos saves no Switch ou celular e desligue a nuvem própria do Fulldex. Já fez isso?", "Back up Switch or phone saves and disable FullDex cloud first. Done?", "Haz una copia en Switch o móvil y desactiva la nube de FullDex. ¿Listo?");
            A("Só na rede de casa. No Switch ou celular, feche o Fulldex, copie estas opções para settings/cloud.ini e reabra o jogo. No PC, mantenha a nuvem do Fulldex desligada.", "Home network only. Close FullDex on Switch or mobile, copy these options to settings/cloud.ini and reopen the game. Keep FullDex cloud disabled on PC.", "Solo red doméstica. Cierra FullDex en Switch o móvil, copia estas opciones en settings/cloud.ini y abre el juego. Mantén desactivada la nube de FullDex en el PC.");
            A("Copiar opções do Fulldex", "Copy FullDex settings", "Copiar opciones de FullDex");
            A("{0}: muitas senhas erradas. Aguarde 5 minutos.", "{0}: too many wrong passwords. Wait 5 minutes.", "{0}: demasiadas contraseñas incorrectas. Espera 5 minutos.");
            A("{0}: confira o usuário e a senha.", "{0}: check username and password.", "{0}: revisa el usuario y la contraseña.");
            // ---------- tempo ----------
            A("agora mesmo", "just now", "ahora mismo");
            A("há {0} min", "{0} min ago", "hace {0} min");
            A("há {0} h", "{0} h ago", "hace {0} h");
            A("há 1 dia", "1 day ago", "hace 1 día");
            A("há {0} dias", "{0} days ago", "hace {0} días");
            A("em instantes", "in a moment", "en un momento");
            A("em {0} min {1} s", "in {0} min {1} s", "en {0} min {1} s");
            A("em {0} s", "in {0} s", "en {0} s");

            // ---------- abas e topo ----------
            A("Os seus saves iguais em todos os aparelhos, com cópia antes de trocar e pergunta quando muda dos dois lados.",
              "Your saves the same on every device, with a backup before replacing and a question when both sides change.",
              "Tus partidas iguales en todos los dispositivos, con copia antes de reemplazar y una pregunta cuando cambian en ambos lados.");
            A("Jogos", "Games", "Juegos");
            A("Aparelhos", "Devices", "Dispositivos");
            A("Atividade", "Activity", "Actividad");
            A("Configurações", "Settings", "Configuración");
            A("Adicionar jogo", "Add game", "Añadir juego");
            A("Sincronizar tudo", "Sync all", "Sincronizar todo");

            // ---------- selos ----------
            A("Sincronizado", "Synced", "Sincronizado");
            A("Sincronizando…", "Syncing…", "Sincronizando…");
            A("Vai enviar", "Will upload", "Se subirá");
            A("Vai baixar", "Will download", "Se descargará");
            A("Manual: precisa enviar", "Manual: needs upload", "Manual: hay que subir");
            A("Manual: precisa baixar", "Manual: needs download", "Manual: hay que descargar");
            A("Conflito: escolha", "Conflict: choose", "Conflicto: elige");
            A("Não sincronizou", "Not synced", "No se sincronizó");
            A("Sem save ainda", "No save yet", "Aún sin partida");
            A("Não está neste aparelho", "Not on this device", "No está en este dispositivo");

            // ---------- atividade e aparelhos ----------
            A("O que o GameModeSync fez neste aparelho (as mais novas em cima). Em amarelo: problemas e avisos.",
              "What GameModeSync did on this device (newest on top). In yellow: problems and warnings.",
              "Lo que GameModeSync hizo en este dispositivo (lo más nuevo arriba). En amarillo: problemas y avisos.");
            A("Os aparelhos que já usaram esta nuvem. Cada um aparece aqui depois de abrir o GameModeSync uma vez.",
              "Devices that have used this cloud. Each one shows up here after opening GameModeSync once.",
              "Los dispositivos que ya usaron esta nube. Cada uno aparece aquí después de abrir GameModeSync una vez.");
            A("Lendo a nuvem…", "Reading the cloud…", "Leyendo la nube…");
            A("Escolha primeiro onde guardar os saves (aba Configurações).", "First choose where to keep your saves (Settings tab).", "Primero elige dónde guardar las partidas (pestaña Configuración).");
            A("(este aparelho)", "(this device)", "(este dispositivo)");
            A("visto pela última vez {0}", "last seen {0}", "visto por última vez {0}");

            // ---------- configurações ----------
            A("Idioma", "Language", "Idioma");
            A("Igual ao Windows", "Same as Windows", "Igual que Windows");
            A("Tema", "Theme", "Tema");
            A("Claro", "Light", "Claro");
            A("Escuro", "Dark", "Oscuro");
            A("Onde guardar os saves", "Where to keep your saves", "Dónde guardar las partidas");
            A("Google Drive (precisa entrar)", "Google Drive (sign-in needed)", "Google Drive (hay que iniciar sesión)");
            A("nada escolhido", "nothing chosen", "nada elegido");
            A("Onde guardar…", "Where to keep…", "Dónde guardar…");
            A("Onde guardar", "Where to keep", "Dónde guardar");
            A("Automático e cópias de segurança", "Automatic sync and backups", "Automático y copias de seguridad");
            A("Automático: desligado neste aparelho.", "Automatic: off on this device.", "Automático: desactivado en este dispositivo.");
            A("Automático: a cada {0} min, nos jogos com automático ligado.", "Automatic: every {0} min, for games with automatic on.", "Automático: cada {0} min, en los juegos con automático activado.");
            A("A nuvem guarda as últimas {0} versões de cada jogo, e este aparelho guarda {1} cópias antes de trocar um save.",
              "The cloud keeps the last {0} versions of each game, and this device keeps {1} backups before replacing a save.",
              "La nube guarda las últimas {0} versiones de cada juego, y este dispositivo guarda {1} copias antes de reemplazar una partida.");
            A("Automático…", "Automatic…", "Automático…");
            A("Cópias de segurança", "Backups", "Copias de seguridad");
            A("Sobre", "About", "Acerca de");
            A("parte do projeto GameModeHub. Código escrito do zero.", "part of the GameModeHub project. Code written from scratch.", "parte del proyecto GameModeHub. Código escrito desde cero.");
            A("Este aparelho: {0}", "This device: {0}", "Este dispositivo: {0}");
            A("dados em {0}", "data in {0}", "datos en {0}");
            A("Política de privacidade", "Privacy policy", "Política de privacidad");

            // ---------- nuvem e Google ----------
            A("Google Drive escolhido, mas esta cópia do GameModeSync foi compilada sem a chave do Google.",
              "Google Drive is selected, but this copy of GameModeSync was built without the Google key.",
              "Se eligió Google Drive, pero esta copia de GameModeSync se compiló sin la clave de Google.");
            A("Google Drive: precisa entrar de novo (aba Configurações → Onde guardar).", "Google Drive: you need to sign in again (Settings tab → Where to keep).", "Google Drive: hay que iniciar sesión de nuevo (pestaña Configuración → Dónde guardar).");
            A("Não consegui abrir a nuvem: {0}", "Couldn't open the cloud: {0}", "No pude abrir la nube: {0}");
            A("Nuvem: ainda não escolhida.", "Cloud: not chosen yet.", "Nube: aún no elegida.");
            A("Nuvem fora do ar: {0}", "Cloud unavailable: {0}", "Nube no disponible: {0}");
            A("Nuvem: {0}", "Cloud: {0}", "Nube: {0}");
            A("Trocar de nuvem", "Change cloud", "Cambiar de nube");
            A("Este aparelho tem {0} jogo(s) ligado(s) à nuvem atual.\n\nAo trocar para {1}, eles ficam soltos aqui (NADA é apagado: nem as pastas de saves, nem a nuvem antiga). Depois é só adicionar de novo na nuvem nova.\n\nContinuar?",
              "This device has {0} game(s) linked to the current cloud.\n\nWhen you switch to {1}, they are unlinked here (NOTHING is deleted: not the save folders, not the old cloud). Then just add them again in the new cloud.\n\nContinue?",
              "Este dispositivo tiene {0} juego(s) vinculado(s) a la nube actual.\n\nAl cambiar a {1}, quedan desvinculados aquí (NADA se borra: ni las carpetas de partidas ni la nube antigua). Después solo hay que añadirlos de nuevo en la nube nueva.\n\n¿Continuar?");
            A("Nuvem trocada: os jogos deste aparelho foram soltos (nada apagado)", "Cloud changed: this device's games were unlinked (nothing deleted)", "Nube cambiada: los juegos de este dispositivo se desvincularon (nada borrado)");
            A("Esta cópia do GameModeSync foi compilada sem a chave do Google (o arquivo google-oauth.json do cadastro no Google Cloud).",
              "This copy of GameModeSync was built without the Google key (the google-oauth.json file from the Google Cloud setup).",
              "Esta copia de GameModeSync se compiló sin la clave de Google (el archivo google-oauth.json del registro en Google Cloud).");
            A("outra conta do Google", "another Google account", "otra cuenta de Google");
            A("Google Drive: esperando você entrar no navegador… (a senha é digitada no site do Google, nunca aqui)",
              "Google Drive: waiting for you to sign in in the browser… (your password is typed on Google's site, never here)",
              "Google Drive: esperando a que inicies sesión en el navegador… (la contraseña se escribe en el sitio de Google, nunca aquí)");
            A("Conectado ao Google Drive (pasta \"GameModeHub\")", "Connected to Google Drive (folder \"GameModeHub\")", "Conectado a Google Drive (carpeta \"GameModeHub\")");
            A("Entrar no Google", "Sign in to Google", "Iniciar sesión en Google");
            A("Entrar no Google Drive", "Sign in to Google Drive", "Iniciar sesión en Google Drive");
            A("Entrar com outra conta", "Sign in with another account", "Iniciar sesión con otra cuenta");
            A("Sair do Google", "Sign out of Google", "Cerrar sesión de Google");
            A("Desconectar este aparelho do Google Drive?\n\nNada é apagado (nem no Drive, nem os saves). A sincronização para até entrar de novo.",
              "Disconnect this device from Google Drive?\n\nNothing is deleted (not in Drive, not your saves). Syncing stops until you sign in again.",
              "¿Desconectar este dispositivo de Google Drive?\n\nNada se borra (ni en Drive ni las partidas). La sincronización se detiene hasta que inicies sesión de nuevo.");
            A("Desconectado do Google Drive", "Disconnected from Google Drive", "Desconectado de Google Drive");
            A("Agora: {0}", "Now: {0}", "Ahora: {0}");
            A("Os saves ficam na pasta \"GameModeHub/Saves\" do seu Drive (dá para ver pelo navegador). O app só enxerga o que ele mesmo criou. A senha é digitada no site do Google, nunca no app.",
              "Saves go to the \"GameModeHub/Saves\" folder in your Drive (you can see it in the browser). The app only sees what it created itself. Your password is typed on Google's site, never in the app.",
              "Las partidas van a la carpeta \"GameModeHub/Saves\" de tu Drive (puedes verla en el navegador). La app solo ve lo que ella misma creó. La contraseña se escribe en el sitio de Google, nunca en la app.");
            A("Esta cópia foi compilada sem a chave do Google.", "This copy was built without the Google key.", "Esta copia se compiló sin la clave de Google.");
            A("UMA PASTA", "A FOLDER", "UNA CARPETA");
            A("Dentro dela o GameModeSync cria a pasta \"GameModeSync\". Pode ser uma pasta do Google Drive para computador, OneDrive, Dropbox ou Syncthing (escolha a MESMA nos outros aparelhos), ou só de teste. Trocar não apaga nada.",
              "GameModeSync creates a \"GameModeSync\" folder inside it. It can be a Google Drive for desktop, OneDrive, Dropbox or Syncthing folder (choose the SAME one on your other devices), or just for testing. Switching deletes nothing.",
              "Dentro de ella GameModeSync crea la carpeta \"GameModeSync\". Puede ser una carpeta de Google Drive para escritorio, OneDrive, Dropbox o Syncthing (elige la MISMA en los otros dispositivos), o solo de prueba. Cambiar no borra nada.");
            A("Última pasta usada: {0}", "Last folder used: {0}", "Última carpeta usada: {0}");
            A("Escolher pasta…", "Choose folder…", "Elegir carpeta…");
            A("Pasta que faz o papel da nuvem", "Folder that acts as the cloud", "Carpeta que hace de nube");
            A("Pasta", "Folder", "Carpeta");
            A("Essa pasta é (ou está dentro de) uma pasta de saves de um jogo. Escolha outra.", "That folder is (or is inside) a game's save folder. Choose another one.", "Esa carpeta es (o está dentro de) una carpeta de partidas de un juego. Elige otra.");
            A("a pasta {0}", "the folder {0}", "la carpeta {0}");
            A("Cancelar", "Cancel", "Cancelar");
            A("Primeiro passo: onde guardar os saves", "First step: where to keep your saves", "Primer paso: dónde guardar las partidas");
            A("Google Drive: os saves ficam na pasta \"GameModeHub/Saves\" do seu Drive. O app só enxerga o que ele mesmo criou.",
              "Google Drive: saves go to the \"GameModeHub/Saves\" folder in your Drive. The app only sees what it created itself.",
              "Google Drive: las partidas van a la carpeta \"GameModeHub/Saves\" de tu Drive. La app solo ve lo que ella misma creó.");
            A("Ou uma PASTA: do Google Drive para computador, OneDrive, Dropbox, Syncthing, ou só de teste.",
              "Or a FOLDER: from Google Drive for desktop, OneDrive, Dropbox, Syncthing, or just for testing.",
              "O una CARPETA: de Google Drive para escritorio, OneDrive, Dropbox, Syncthing, o solo de prueba.");
            A("Usar uma pasta", "Use a folder", "Usar una carpeta");

            // ---------- automático ----------
            A("Automático", "Automatic", "Automático");
            A("Automático desligado neste aparelho: use \"Sincronizar agora\".", "Automatic is off on this device: use \"Sync now\".", "Automático desactivado en este dispositivo: usa \"Sincronizar ahora\".");
            A("Automático: quem está cuidando é o outro programa aberto (GameModeHub ou outra janela do GameModeSync).",
              "Automatic: the other open program is handling it (GameModeHub or another GameModeSync window).",
              "Automático: se encarga el otro programa abierto (GameModeHub u otra ventana de GameModeSync).");
            A("Automático: conferindo os jogos agora…", "Automatic: checking games now…", "Automático: revisando los juegos ahora…");
            A("Automático: a cada {0} min · próxima verificação {1}", "Automatic: every {0} min · next check {1}", "Automático: cada {0} min · próxima revisión {1}");
            A("Automático: {0}", "Automatic: {0}", "Automático: {0}");
            A("De tempos em tempos o GameModeSync confere os jogos com \"automático\" ligado e envia ou baixa sozinho. Conflitos e pastas vazias NUNCA são resolvidos sozinhos: ficam esperando você.",
              "Every now and then GameModeSync checks the games with \"automatic\" on and uploads or downloads by itself. Conflicts and empty folders are NEVER resolved by themselves: they wait for you.",
              "Cada cierto tiempo GameModeSync revisa los juegos con \"automático\" activado y sube o descarga solo. Los conflictos y las carpetas vacías NUNCA se resuelven solos: te esperan.");
            A("Ligado neste aparelho", "On for this device", "Activado en este dispositivo");
            A("A cada quantos minutos (1 a 120):", "Every how many minutes (1 to 120):", "Cada cuántos minutos (1 a 120):");
            A("Salvar", "Save", "Guardar");
            A("Use um número de 1 a 120.", "Use a number from 1 to 120.", "Usa un número del 1 al 120.");

            // ---------- lista de jogos ----------
            A("Nenhum jogo ainda. Clique em \"+ Adicionar jogo\" e escolha a pasta de saves de um emulador ou jogo.",
              "No games yet. Click \"+ Add game\" and choose the save folder of an emulator or game.",
              "Aún no hay juegos. Haz clic en \"+ Añadir juego\" y elige la carpeta de partidas de un emulador o juego.");
            A("Nuvem: versão {0}, de {1}, {2}, {3} arquivo(s), {4}", "Cloud: version {0}, from {1}, {2}, {3} file(s), {4}", "Nube: versión {0}, de {1}, {2}, {3} archivo(s), {4}");
            A("(em branco)", "(blank)", "(en blanco)");
            A("automático DESLIGADO", "automatic OFF", "automático DESACTIVADO");
            A("(vazia)", "(empty)", "(vacía)");
            A("{0} arquivo(s), {1}", "{0} file(s), {1}", "{0} archivo(s), {1}");
            A("mudou em {0}", "changed on {0}", "cambió el {0}");
            A("em branco", "blank", "en blanco");
            A("Neste aparelho: {0}", "On this device: {0}", "En este dispositivo: {0}");
            A("Última sincronização neste aparelho: {0}", "Last sync on this device: {0}", "Última sincronización en este dispositivo: {0}");
            A("Não troca o save com aberto: {0}", "Won't replace the save while open: {0}", "No reemplaza la partida mientras esté abierto: {0}");
            A("Ligar a uma pasta deste aparelho…", "Link to a folder on this device…", "Vincular a una carpeta de este dispositivo…");
            A("Ficar com o deste aparelho", "Keep this device's", "Quedarse con la de este dispositivo");
            A("Ficar com o da nuvem", "Keep the cloud's", "Quedarse con la de la nube");
            A("Guardar os dois", "Keep both", "Guardar las dos");
            A("Sincronizar agora", "Sync now", "Sincronizar ahora");
            A("Abrir pasta", "Open folder", "Abrir carpeta");
            A("Versões…", "Versions…", "Versiones…");
            A("Opções…", "Options…", "Opciones…");

            // ---------- ações ----------
            A("Neste aparelho: {0} arquivo(s), {1}", "On this device: {0} file(s), {1}", "En este dispositivo: {0} archivo(s), {1}");
            A("Na nuvem: versão {0}, de {1}, {2}", "In the cloud: version {0}, from {1}, {2}", "En la nube: versión {0}, de {1}, {2}");
            A("O save DESTE aparelho vai para a nuvem e para os outros aparelhos.\nO da nuvem não se perde: continua em \"Versões\".",
              "THIS device's save goes to the cloud and to your other devices.\nThe cloud's one is not lost: it stays in \"Versions\".",
              "La partida de ESTE dispositivo va a la nube y a los otros dispositivos.\nLa de la nube no se pierde: sigue en \"Versiones\".");
            A("O save da NUVEM vem para este aparelho.\nAntes, o deste aparelho é copiado para as cópias de segurança.",
              "The CLOUD's save comes to this device.\nFirst, this device's save is copied to the backups.",
              "La partida de la NUBE viene a este dispositivo.\nAntes, la de este dispositivo se copia a las copias de seguridad.");
            A("O save da NUVEM vem para este aparelho, e o deste aparelho fica guardado numa cópia separada que nunca é apagada sozinha (pasta \"Cópias de segurança\").",
              "The CLOUD's save comes to this device, and this device's save is kept in a separate copy that is never deleted automatically (\"Backups\" folder).",
              "La partida de la NUBE viene a este dispositivo, y la de este dispositivo se guarda en una copia aparte que nunca se borra sola (carpeta \"Copias de seguridad\").");
            A("Continuar?", "Continue?", "¿Continuar?");
            A("Nada precisava mudar.", "Nothing needed to change.", "No hacía falta cambiar nada.");
            A("{0} jogo(s) sincronizado(s).", "{0} game(s) synced.", "{0} juego(s) sincronizado(s).");
            A("{0} jogo(s) esperando você (veja os avisos amarelos e vermelhos).", "{0} game(s) waiting for you (see the yellow and red warnings).", "{0} juego(s) esperándote (mira los avisos amarillos y rojos).");
            A("Um \"jogo\" é uma pasta de saves: pode ser de um jogo só ou de um emulador inteiro (ex.: a pasta saves do RetroArch).\nSe o jogo já está na nuvem (veio de outro aparelho), não crie de novo: use \"Ligar a uma pasta deste aparelho\" no cartão dele.",
              "A \"game\" is a save folder: it can be for a single game or a whole emulator (e.g. RetroArch's saves folder).\nIf the game is already in the cloud (it came from another device), don't create it again: use \"Link to a folder on this device\" on its card.",
              "Un \"juego\" es una carpeta de partidas: puede ser de un solo juego o de un emulador entero (ej.: la carpeta saves de RetroArch).\nSi el juego ya está en la nube (vino de otro dispositivo), no lo crees de nuevo: usa \"Vincular a una carpeta de este dispositivo\" en su tarjeta.");
            A("Nome:", "Name:", "Nombre:");
            A("Pasta de saves:", "Save folder:", "Carpeta de partidas:");
            A("Pasta de saves do jogo ou do emulador", "Save folder of the game or emulator", "Carpeta de partidas del juego o del emulador");
            A("A pasta está vazia.", "The folder is empty.", "La carpeta está vacía.");
            A("todos em branco (sem dado nenhum)", "all blank (no data at all)", "todos en blanco (sin ningún dato)");
            A("Programa do emulador (opcional). Com ele aberto o GameModeSync não troca o save. Ex.: Cemu, pcsx2-qt, azahar, retroarch. Vários: separe por vírgula.",
              "Emulator program (optional). While it is open, GameModeSync won't replace the save. E.g.: Cemu, pcsx2-qt, azahar, retroarch. Several: separate with commas.",
              "Programa del emulador (opcional). Mientras esté abierto, GameModeSync no reemplaza la partida. Ej.: Cemu, pcsx2-qt, azahar, retroarch. Varios: sepáralos con comas.");
            A("Adicionar e enviar", "Add and upload", "Añadir y subir");
            A("Pasta de saves de \"{0}\" neste aparelho", "Save folder for \"{0}\" on this device", "Carpeta de partidas de \"{0}\" en este dispositivo");
            A("A pasta tem {0} arquivo(s) com save. Se for diferente do da nuvem, eu vou perguntar qual fica (nada é apagado).",
              "The folder has {0} file(s) with saves. If it's different from the cloud's, I'll ask which one to keep (nothing is deleted).",
              "La carpeta tiene {0} archivo(s) con partidas. Si es distinta de la de la nube, preguntaré cuál se queda (nada se borra).");
            A("A pasta não tem save: o da nuvem vai ser baixado para ela.", "The folder has no save: the cloud's will be downloaded into it.", "La carpeta no tiene partida: se descargará la de la nube.");
            A("Ligar \"{0}\" à pasta\n{1}\n\n{2}\n\nContinuar?", "Link \"{0}\" to the folder\n{1}\n\n{2}\n\nContinue?", "Vincular \"{0}\" a la carpeta\n{1}\n\n{2}\n\n¿Continuar?");
            A("Versões de {0}", "Versions of {0}", "Versiones de {0}");
            A("A nuvem guarda as últimas {0}. Voltar para uma versão antiga faz uma cópia do save deste aparelho antes e envia a versão escolhida para todos os aparelhos como versão nova.",
              "The cloud keeps the last {0}. Going back to an old version first backs up this device's save, then sends the chosen version to every device as a new version.",
              "La nube guarda las últimas {0}. Volver a una versión antigua primero copia la partida de este dispositivo y luego envía la versión elegida a todos los dispositivos como versión nueva.");
            A("Voltar para esta", "Go back to this one", "Volver a esta");
            A("Voltar para a versão {0} ({1}, de {2})?\n\nO save atual deste aparelho vai para as cópias de segurança e a versão {0} vira a mais nova em todos os aparelhos.",
              "Go back to version {0} ({1}, from {2})?\n\nThis device's current save goes to the backups and version {0} becomes the newest on every device.",
              "¿Volver a la versión {0} ({1}, de {2})?\n\nLa partida actual de este dispositivo va a las copias de seguridad y la versión {0} pasa a ser la más nueva en todos los dispositivos.");
            A("Versão {0} · {1} · {2} · {3} arquivo(s), {4}", "Version {0} · {1} · {2} · {3} file(s), {4}", "Versión {0} · {1} · {2} · {3} archivo(s), {4}");
            A("Fechar", "Close", "Cerrar");
            A("Versões", "Versions", "Versiones");
            A("Opções de {0}", "Options for {0}", "Opciones de {0}");
            A("Nome (vale para todos os aparelhos):", "Name (applies to every device):", "Nombre (vale para todos los dispositivos):");
            A("Automático (vale para todos os aparelhos)", "Automatic (applies to every device)", "Automático (vale para todos los dispositivos)");
            A("Programa do emulador neste aparelho (com ele aberto não troca o save; separe por vírgula):",
              "Emulator program on this device (while it's open the save isn't replaced; separate with commas):",
              "Programa del emulador en este dispositivo (mientras esté abierto no se reemplaza la partida; separa con comas):");
            A("Soltar deste aparelho", "Unlink from this device", "Desvincular de este dispositivo");
            A("Soltar este jogo DESTE aparelho?\n\nNada é apagado: a pasta continua igual e a nuvem também. Só para de sincronizar aqui.",
              "Unlink this game from THIS device?\n\nNothing is deleted: the folder stays the same and so does the cloud. It just stops syncing here.",
              "¿Desvincular este juego de ESTE dispositivo?\n\nNada se borra: la carpeta sigue igual y la nube también. Solo deja de sincronizarse aquí.");
            A("Excluir da nuvem: o jogo sai da nuvem para TODOS os aparelhos e vai para a lixeira (no Google Drive dá para recuperar por 30 dias). Os saves nas pastas dos aparelhos NÃO são apagados.",
              "Delete from cloud: the game leaves the cloud for ALL devices and goes to the trash (in Google Drive it can be recovered for 30 days). The saves in the devices' folders are NOT deleted.",
              "Borrar de la nube: el juego sale de la nube para TODOS los dispositivos y va a la papelera (en Google Drive se puede recuperar durante 30 días). Las partidas en las carpetas de los dispositivos NO se borran.");
            A("Excluir da nuvem…", "Delete from cloud…", "Borrar de la nube…");
            A("Excluir da nuvem", "Delete from cloud", "Borrar de la nube");
            A("Excluir \"{0}\" da nuvem?\n\n• Ele some da nuvem e de todos os aparelhos ({1} versão(ões) vão juntas para a lixeira).\n• Os saves nas pastas dos aparelhos continuam onde estão.\n• No Google Drive dá para recuperar pela lixeira por 30 dias.\n\nContinuar?",
              "Delete \"{0}\" from the cloud?\n\n• It disappears from the cloud and from every device ({1} version(s) go to the trash with it).\n• The saves in the devices' folders stay where they are.\n• In Google Drive it can be recovered from the trash for 30 days.\n\nContinue?",
              "¿Borrar \"{0}\" de la nube?\n\n• Desaparece de la nube y de todos los dispositivos ({1} versión(es) van con él a la papelera).\n• Las partidas en las carpetas de los dispositivos siguen donde están.\n• En Google Drive se puede recuperar desde la papelera durante 30 días.\n\n¿Continuar?");
            A("Opções", "Options", "Opciones");

            // ---------- programa ----------
            A("O GameModeSync já está aberto.", "GameModeSync is already open.", "GameModeSync ya está abierto.");
            A("Erro na tela: {0}", "Screen error: {0}", "Error en la pantalla: {0}");
            A("Aconteceu um erro, mas os seus saves não foram mexidos:", "Something went wrong, but your saves were not touched:", "Ocurrió un error, pero tus partidas no se tocaron:");
            A("{0} aberto (dados em {1})", "{0} opened (data in {1})", "{0} abierto (datos en {1})");
            A("estado.json ilegível ({0}); guardei uma cópia em estado.json.estragado", "estado.json unreadable ({0}); kept a copy in estado.json.estragado", "estado.json ilegible ({0}); guardé una copia en estado.json.estragado");

            // ---------- motor ----------
            A("Não consegui ler o jogo {0} da nuvem ({1})", "Couldn't read game {0} from the cloud ({1})", "No pude leer el juego {0} de la nube ({1})");
            A("(jogo que não está mais na nuvem)", "(game no longer in the cloud)", "(juego que ya no está en la nube)");
            A("Este jogo sumiu da nuvem. A pasta deste aparelho não foi mexida: {0}", "This game disappeared from the cloud. This device's folder was not touched: {0}", "Este juego desapareció de la nube. La carpeta de este dispositivo no se tocó: {0}");
            A("Não está ligado a nenhuma pasta deste aparelho.", "Not linked to any folder on this device.", "No está vinculado a ninguna carpeta de este dispositivo.");
            A("A nuvem ainda não tem save deste jogo.", "The cloud has no save for this game yet.", "La nube aún no tiene partida de este juego.");
            A("Ainda não há save nem aqui nem na nuvem.", "There's no save yet, neither here nor in the cloud.", "Aún no hay partida ni aquí ni en la nube.");
            A("A pasta só tem arquivos em branco: nada para enviar.", "The folder only has blank files: nothing to upload.", "La carpeta solo tiene archivos en blanco: nada que subir.");
            A("Igual à nuvem.", "Same as the cloud.", "Igual que la nube.");
            A("Este aparelho ainda não tem save: vai baixar o da nuvem.", "This device has no save yet: the cloud's will be downloaded.", "Este dispositivo aún no tiene partida: se descargará la de la nube.");
            A("A nuvem só tem arquivos em branco: vai enviar o deste aparelho.", "The cloud only has blank files: this device's save will be uploaded.", "La nube solo tiene archivos en blanco: se subirá la de este dispositivo.");
            A("Este aparelho e a nuvem têm saves DIFERENTES deste jogo. Escolha qual fica.", "This device and the cloud have DIFFERENT saves for this game. Choose which one stays.", "Este dispositivo y la nube tienen partidas DISTINTAS de este juego. Elige cuál se queda.");
            A("A pasta deste aparelho ficou VAZIA, mas a nuvem tem save. Não vou enviar. Para trazer o da nuvem, use \"Ficar com o da nuvem\".",
              "This device's folder became EMPTY, but the cloud has a save. I won't upload. To bring the cloud's, use \"Keep the cloud's\".",
              "La carpeta de este dispositivo quedó VACÍA, pero la nube tiene partida. No voy a subir nada. Para traer la de la nube, usa \"Quedarse con la de la nube\".");
            A("Os arquivos deste aparelho ficaram EM BRANCO, mas a nuvem tem save. Não vou enviar. Para trazer o da nuvem, use \"Ficar com o da nuvem\".",
              "This device's files became BLANK, but the cloud has a save. I won't upload. To bring the cloud's, use \"Keep the cloud's\".",
              "Los archivos de este dispositivo quedaron EN BLANCO, pero la nube tiene partida. No voy a subir nada. Para traer la de la nube, usa \"Quedarse con la de la nube\".");
            A("Em dia.", "Up to date.", "Al día.");
            A("O save deste aparelho mudou.", "This device's save changed.", "La partida de este dispositivo cambió.");
            A("Tem save mais novo na nuvem (de {0}).", "There's a newer save in the cloud (from {0}).", "Hay una partida más nueva en la nube (de {0}).");
            A("O save mudou AQUI e também na nuvem (em {0}). Escolha qual fica.", "The save changed HERE and also in the cloud (on {0}). Choose which one stays.", "La partida cambió AQUÍ y también en la nube (en {0}). Elige cuál se queda.");
            A("A pasta não existe.", "The folder doesn't exist.", "La carpeta no existe.");
            A("Essa pasta (ou uma dentro dela) já é de outro jogo deste aparelho: {0}", "That folder (or one inside it) already belongs to another game on this device: {0}", "Esa carpeta (o una dentro de ella) ya es de otro juego de este dispositivo: {0}");
            A("Dê um nome ao jogo.", "Give the game a name.", "Ponle un nombre al juego.");
            A("Jogo criado: \"{0}\" com a pasta {1}", "Game created: \"{0}\" with folder {1}", "Juego creado: \"{0}\" con la carpeta {1}");
            A("Esse jogo não existe na nuvem.", "That game doesn't exist in the cloud.", "Ese juego no existe en la nube.");
            A("\"{0}\" ligado à pasta {1}", "\"{0}\" linked to folder {1}", "\"{0}\" vinculado a la carpeta {1}");
            A("Uma sincronização está rodando. Tente de novo daqui a pouco.", "A sync is running. Try again in a moment.", "Hay una sincronización en curso. Inténtalo de nuevo en un momento.");
            A("Não consegui tirar da nuvem: {0}", "Couldn't remove it from the cloud: {0}", "No pude quitarlo de la nube: {0}");
            A("\"{0}\" excluído da nuvem (foi para a lixeira; os saves dos aparelhos não foram mexidos)", "\"{0}\" deleted from the cloud (moved to the trash; the devices' saves were not touched)", "\"{0}\" borrado de la nube (fue a la papelera; las partidas de los dispositivos no se tocaron)");
            A("Não consegui anotar a pasta na nuvem: {0}", "Couldn't record the folder in the cloud: {0}", "No pude anotar la carpeta en la nube: {0}");
            A("Jogo {0} desligado deste aparelho (nada foi apagado)", "Game {0} unlinked from this device (nothing was deleted)", "Juego {0} desvinculado de este dispositivo (no se borró nada)");
            A("Outro aparelho está mexendo neste jogo agora. Tente de novo.", "Another device is changing this game right now. Try again.", "Otro dispositivo está modificando este juego ahora. Inténtalo de nuevo.");
            A("Outra sincronização está rodando (aqui ou no GameModeHub). Tente de novo daqui a pouco.", "Another sync is running (here or in GameModeHub). Try again in a moment.", "Hay otra sincronización en curso (aquí o en GameModeHub). Inténtalo de nuevo en un momento.");
            A("Este jogo não está ligado a uma pasta deste aparelho.", "This game isn't linked to a folder on this device.", "Este juego no está vinculado a una carpeta de este dispositivo.");
            A("Não consegui ler a nuvem: {0}", "Couldn't read the cloud: {0}", "No pude leer la nube: {0}");
            A("Este jogo não existe mais na nuvem. A pasta deste aparelho não foi mexida.", "This game no longer exists in the cloud. This device's folder was not touched.", "Este juego ya no existe en la nube. La carpeta de este dispositivo no se tocó.");
            A("A pasta deste aparelho está vazia: não há o que enviar.", "This device's folder is empty: there's nothing to upload.", "La carpeta de este dispositivo está vacía: no hay nada que subir.");
            A("\"{0}\": conflito, esperando você escolher", "\"{0}\": conflict, waiting for you to choose", "\"{0}\": conflicto, esperando a que elijas");
            A("Cancelado.", "Cancelled.", "Cancelado.");
            A("Erro: {0}", "Error: {0}", "Error: {0}");
            A("A pasta está vazia: não há o que enviar.", "The folder is empty: there's nothing to upload.", "La carpeta está vacía: no hay nada que subir.");
            A("RECUSEI enviar: os arquivos deste aparelho estão em branco e a nuvem tem save com conteúdo.", "REFUSED to upload: this device's files are blank and the cloud has a save with content.", "ME NEGUÉ a subir: los archivos de este dispositivo están en blanco y la nube tiene una partida con contenido.");
            A("Outro aparelho enviou este jogo ao mesmo tempo. Nada foi perdido: sincronize de novo para ver quem ficou.", "Another device uploaded this game at the same time. Nothing was lost: sync again to see which one stayed.", "Otro dispositivo subió este juego al mismo tiempo. No se perdió nada: sincroniza de nuevo para ver cuál quedó.");
            A("\"{0}\": enviado (versão {1}, {2} arquivo(s), {3})", "\"{0}\": uploaded (version {1}, {2} file(s), {3})", "\"{0}\": subido (versión {1}, {2} archivo(s), {3})");
            A("Enviado para a nuvem (versão {0}).", "Uploaded to the cloud (version {0}).", "Subido a la nube (versión {0}).");
            A("Arquivos demais na pasta.", "Too many files in the folder.", "Demasiados archivos en la carpeta.");
            A("A pasta passa de 4 GB.", "The folder is over 4 GB.", "La carpeta supera los 4 GB.");
            A("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.", "Close {0} first: while it's open the save would be overwritten when it closes.", "Cierra {0} antes: con él abierto la partida se sobrescribiría al cerrarlo.");
            A("RECUSEI baixar: {0} O save deste aparelho não foi mexido.", "REFUSED to download: {0} This device's save was not touched.", "ME NEGUÉ a descargar: {0} La partida de este dispositivo no se tocó.");
            A("RECUSEI baixar: a nuvem só tem arquivos em branco e este aparelho tem save com conteúdo.", "REFUSED to download: the cloud only has blank files and this device has a save with content.", "ME NEGUÉ a descargar: la nube solo tiene archivos en blanco y este dispositivo tiene una partida con contenido.");
            A("\"{0}\": baixada a versão {1} (de {2})", "\"{0}\": downloaded version {1} (from {2})", "\"{0}\": descargada la versión {1} (de {2})");
            A("; cópia do save anterior em {0}", "; backup of the previous save in {0}", "; copia de la partida anterior en {0}");
            A("Baixado da nuvem (versão {0}, de {1}).", "Downloaded from the cloud (version {0}, from {1}).", "Descargado de la nube (versión {0}, de {1}).");
            A("O save anterior foi guardado.", "The previous save was kept.", "La partida anterior se guardó.");
            A("a cópia da nuvem tem um arquivo que não está na lista ({0}).", "the cloud copy has a file that isn't on the list ({0}).", "la copia de la nube tiene un archivo que no está en la lista ({0}).");
            A("a cópia da nuvem está estragada ({0}).", "the cloud copy is damaged ({0}).", "la copia de la nube está dañada ({0}).");
            A("falta um arquivo na cópia da nuvem ({0}).", "a file is missing from the cloud copy ({0}).", "falta un archivo en la copia de la nube ({0}).");
            A("Outra sincronização está rodando. Tente de novo daqui a pouco.", "Another sync is running. Try again in a moment.", "Hay otra sincronización en curso. Inténtalo de nuevo en un momento.");
            A("A nuvem não tem save deste jogo.", "The cloud has no save for this game.", "La nube no tiene partida de este juego.");
            A("Essa versão não existe mais.", "That version no longer exists.", "Esa versión ya no existe.");
            A("Voltou para a versão {0}; ela foi enviada como versão nova para todos os aparelhos.", "Went back to version {0}; it was sent as a new version to every device.", "Se volvió a la versión {0}; se envió como versión nueva a todos los dispositivos.");

            // ---------- pastas ----------
            A("A pasta tem mais de {0} arquivos: não parece uma pasta de saves.", "The folder has more than {0} files: it doesn't look like a save folder.", "La carpeta tiene más de {0} archivos: no parece una carpeta de partidas.");
            A("A pasta passa de 4 GB: não parece uma pasta de saves.", "The folder is over 4 GB: it doesn't look like a save folder.", "La carpeta supera los 4 GB: no parece una carpeta de partidas.");
            A("Não consegui ler a pasta ({0}).", "Couldn't read the folder ({0}).", "No pude leer la carpeta ({0}).");
            A("Escolha uma pasta.", "Choose a folder.", "Elige una carpeta.");
            A("O caminho não pode ter \"..\".", "The path can't contain \"..\".", "La ruta no puede tener \"..\".");
            A("Caminho inválido.", "Invalid path.", "Ruta no válida.");
            A("Use o caminho completo da pasta.", "Use the folder's full path.", "Usa la ruta completa de la carpeta.");
            A("Não dá para usar a raiz de um disco inteiro.", "You can't use the root of a whole drive.", "No se puede usar la raíz de un disco entero.");
            A("Essa pasta é grande demais (é uma pasta do sistema ou a sua pasta inteira). Escolha a pasta de saves do jogo ou do emulador.",
              "That folder is too broad (it's a system folder or your whole user folder). Choose the save folder of the game or emulator.",
              "Esa carpeta es demasiado amplia (es una carpeta del sistema o toda tu carpeta). Elige la carpeta de partidas del juego o del emulador.");
            A("Caminho inválido dentro do save: {0}", "Invalid path inside the save: {0}", "Ruta no válida dentro de la partida: {0}");
            A("Caminho fora da pasta: {0}", "Path outside the folder: {0}", "Ruta fuera de la carpeta: {0}");
            A("Caminho inválido: {0}", "Invalid path: {0}", "Ruta no válida: {0}");
            A("Pasta {0}", "Folder {0}", "Carpeta {0}");
            A("pasta \"{0}\"", "folder \"{0}\"", "carpeta \"{0}\"");
            A("muda para {0} quando atualizar: {1}", "moves to {0} once updated: {1}", "pasa a {0} cuando se actualice: {1}");
            A("Escolha a pasta da nuvem.", "Choose the cloud folder.", "Elige la carpeta de la nube.");
            A("A pasta da nuvem está ocupada por outro aparelho. Tente de novo.", "The cloud folder is busy with another device. Try again.", "La carpeta de la nube está ocupada por otro dispositivo. Inténtalo de nuevo.");
            A("Não achei na nuvem: {0}", "Not found in the cloud: {0}", "No lo encontré en la nube: {0}");
            A("Outro aparelho mudou {0} ao mesmo tempo.", "Another device changed {0} at the same time.", "Otro dispositivo cambió {0} al mismo tiempo.");

            // ---------- 0.3: configurações, avisos, colar caminho, atualizar ----------
            A("Este aparelho", "This device", "Este dispositivo");
            A("Nome deste aparelho (aparece nos outros aparelhos e nas versões):", "Name of this device (shown on your other devices and in versions):", "Nombre de este dispositivo (aparece en los otros dispositivos y en las versiones):");
            A("Salvar nome", "Save name", "Guardar nombre");
            A("Use um nome de 1 a 40 letras.", "Use a name with 1 to 40 characters.", "Usa un nombre de 1 a 40 letras.");
            A("Nome deste aparelho: {0}", "Name of this device: {0}", "Nombre de este dispositivo: {0}");
            A("O motor espera você escolher onde guardar os saves.", "The engine is waiting for you to choose where to keep your saves.", "El motor espera que elijas dónde guardar las partidas.");
            A("O motor está rodando neste aparelho.", "The engine is running on this device.", "El motor está funcionando en este dispositivo.");
            A("Quem sincroniza sozinho é o outro programa aberto (GameModeHub ou outra janela).", "The other open program syncs automatically (GameModeHub or another window).", "El otro programa abierto sincroniza solo (GameModeHub u otra ventana).");
            A("Iniciar e avisos", "Startup and notifications", "Inicio y avisos");
            A("Abrir junto com o Windows (fica perto do relógio, sem abrir a janela)", "Open with Windows (stays next to the clock, without opening the window)", "Abrir junto con Windows (queda junto al reloj, sin abrir la ventana)");
            A("Ao fechar a janela, continuar rodando perto do relógio (o automático continua)", "When closing the window, keep running next to the clock (automatic sync continues)", "Al cerrar la ventana, seguir funcionando junto al reloj (el automático sigue)");
            A("Avisar com notificação do Windows quando um jogo não sincronizar ou der conflito", "Show a Windows notification when a game doesn't sync or has a conflict", "Avisar con una notificación de Windows cuando un juego no se sincronice o tenga un conflicto");
            A("Testar notificação", "Test notification", "Probar notificación");
            A("Assim aparece um aviso do GameModeSync.", "This is how a GameModeSync notice looks.", "Así aparece un aviso de GameModeSync.");
            A("Cópias de segurança por jogo neste aparelho (1 a 50; cada jogo pode ter o seu número em \"Opções…\"):", "Backups per game on this device (1 to 50; each game can have its own number in \"Options…\"):", "Copias de seguridad por juego en este dispositivo (1 a 50; cada juego puede tener su propio número en \"Opciones…\"):");
            A("Use um número de 1 a 50.", "Use a number from 1 to 50.", "Usa un número del 1 al 50.");
            A("Cópias de segurança deste jogo neste aparelho (1 a 50; vazio = o padrão, {0}):", "Backups of this game on this device (1 to 50; empty = the default, {0}):", "Copias de seguridad de este juego en este dispositivo (1 a 50; vacío = el predeterminado, {0}):");
            A("Procurar versão nova sozinho ao abrir", "Check for a new version when opening", "Buscar versión nueva al abrir");
            A("Procurar atualização", "Check for updates", "Buscar actualización");
            A("Atualizar para a {0}", "Update to {0}", "Actualizar a la {0}");
            A("Atualizar agora", "Update now", "Actualizar ahora");
            A("Atualizar", "Update", "Actualizar");
            A("Versão nova: {0}", "New version: {0}", "Versión nueva: {0}");
            A("Versão nova do GameModeSync disponível: {0}", "New GameModeSync version available: {0}", "Nueva versión de GameModeSync disponible: {0}");
            A("Não consegui ver no GitHub: {0}", "Couldn't check GitHub: {0}", "No pude consultar GitHub: {0}");
            A("Você já está com a versão mais nova ({0}).", "You already have the newest version ({0}).", "Ya tienes la versión más nueva ({0}).");
            A("Atualizar o GameModeSync de {0} para {1}?\n\nQuem atualiza é o GameModeHub. O GameModeSync termina a sincronização que estiver rodando, abre o GameModeHub e fecha. Os seus jogos, saves e o login não mudam.",
              "Update GameModeSync from {0} to {1}?\n\nGameModeHub does the update. GameModeSync finishes any running sync, opens GameModeHub and closes. Your games, saves and sign-in don't change.",
              "¿Actualizar GameModeSync de {0} a {1}?\n\nQuien actualiza es GameModeHub. GameModeSync termina la sincronización en curso, abre GameModeHub y se cierra. Tus juegos, partidas y la sesión no cambian.");
            A("Já saiu a versão {0}, e quem atualiza é o GameModeHub. Ele não foi encontrado neste PC.\n\nAbrir a página para baixar o GameModeHub? O GameModeSync continua aberto.",
              "Version {0} is out, and GameModeHub does the update. It wasn't found on this PC.\n\nOpen the page to download GameModeHub? GameModeSync stays open.",
              "Ya salió la versión {0}, y quien actualiza es GameModeHub. No se encontró en este PC.\n\n¿Abrir la página para descargar GameModeHub? GameModeSync sigue abierto.");
            A("Esperando a sincronização terminar para abrir o GameModeHub…", "Waiting for the sync to finish before opening GameModeHub…", "Esperando a que termine la sincronización para abrir GameModeHub…");
            A("Não consegui abrir o GameModeHub. Abra ele você mesmo para atualizar; o GameModeSync continua aberto.", "Couldn't open GameModeHub. Open it yourself to update; GameModeSync stays open.", "No pude abrir GameModeHub. Ábrelo tú para actualizar; GameModeSync sigue abierto.");
            A("Baixando a versão {0}…", "Downloading version {0}…", "Descargando la versión {0}…");
            A("A lista de conferência (SHA256SUMS.txt) da versão nova está estranha. Nada foi trocado.", "The new version's checksum list (SHA256SUMS.txt) looks wrong. Nothing was replaced.", "La lista de verificación (SHA256SUMS.txt) de la versión nueva es extraña. No se reemplazó nada.");
            A("O arquivo baixado não bate com a conferência (SHA-256). Nada foi trocado; tente de novo mais tarde.", "The downloaded file doesn't match the checksum (SHA-256). Nothing was replaced; try again later.", "El archivo descargado no coincide con la verificación (SHA-256). No se reemplazó nada; inténtalo más tarde.");
            A("Não consegui atualizar: {0}. O GameModeSync de agora continua.", "Couldn't update: {0}. The current GameModeSync keeps running.", "No pude actualizar: {0}. El GameModeSync actual sigue funcionando.");
            A("Não consegui mudar o início com o Windows: {0}", "Couldn't change starting with Windows: {0}", "No pude cambiar el inicio con Windows: {0}");
            A("Abrir GameModeSync", "Open GameModeSync", "Abrir GameModeSync");
            // 0.13 (abas de cada aparelho)
            A("Esconder", "Hide", "Ocultar");
            A("Lendo…", "Reading…", "Leyendo…");
            A("Mandar os saves do cartão agora", "Send the card saves now", "Enviar ahora las partidas de la tarjeta");
            A("Não consegui falar com o serviço do GameModeSync.", "Could not talk to the GameModeSync service.", "No pude hablar con el servicio de GameModeSync.");
            A("Pronto.", "Done.", "Listo.");
            A("Mostrar", "Show", "Mostrar");
            A("RetroArch (rede)", "RetroArch (network)", "RetroArch (red)");
            A("Servidor da rede de casa", "Home network server", "Servidor de la red de casa");
            A("Servidor ligado.", "Server on.", "Servidor encendido.");
            A("Switch pela rede (Wi-Fi de casa)", "Switch over the network (home Wi-Fi)", "Switch por la red (Wi-Fi de casa)");
            A("O mesmo servidor atende o 3DS, o Switch, o RetroArch e o Fulldex. Ligar aqui liga para todos.", "The same server serves the 3DS, the Switch, RetroArch and Fulldex. Turning it on here turns it on for all.", "El mismo servidor atiende la 3DS, la Switch, RetroArch y Fulldex. Encenderlo aquí lo enciende para todos.");
            A("Ligue o servidor da rede de casa (abaixo) para o Fulldex funcionar.", "Turn on the home network server (below) for Fulldex to work.", "Enciende el servidor de la red de casa (abajo) para que Fulldex funcione.");
            A("Ligue o servidor da rede de casa (abaixo) para o RetroArch funcionar.", "Turn on the home network server (below) for RetroArch to work.", "Enciende el servidor de la red de casa (abajo) para que RetroArch funcione.");
            // 0.12.3 (Linux/Deck)
            A("Ou escreva (ou cole) o caminho da pasta:", "Or type (or paste) the folder path:", "O escribe (o pega) la ruta de la carpeta:");
            A("Pastas achadas com nome parecido:", "Folders found with a similar name:", "Carpetas encontradas con nombre parecido:");
            A("Escreva o caminho completo da pasta (começando com / ou ~/).", "Type the full folder path (starting with / or ~/).", "Escribe la ruta completa de la carpeta (empezando con / o ~/).");
            A("A pasta {0} não existe. Criar agora? Ela começa vazia e o save da nuvem vem para ela.", "The folder {0} doesn't exist. Create it now? It starts empty and the cloud save comes to it.", "La carpeta {0} no existe. ¿Crearla ahora? Empieza vacía y la partida de la nube llega a ella.");
            A("Outra pasta: escreva o nome do jogo e o caminho da pasta de saves.", "Another folder: type the game's name and the save folder path.", "Otra carpeta: escribe el nombre del juego y la ruta de la carpeta de partidas.");
            A("Nome do jogo", "Game name", "Nombre del juego");
            A("Ligar a esta pasta", "Link to this folder", "Vincular a esta carpeta");
            // 0.12.2 (Linux/Deck)
            A("Instalando…", "Installing…", "Instalando…");
            A("Erro na janela: {0}", "Window error: {0}", "Error en la ventana: {0}");
            A("Não achei o programa para trocar.", "Couldn't find the program to replace.", "No encontré el programa para reemplazarlo.");
            A("O pacote da versão nova não tem o programa. Nada foi trocado.", "The new version's package doesn't contain the program. Nothing was replaced.", "El paquete de la versión nueva no tiene el programa. No se reemplazó nada.");
            A("Atualizar o GameModeSync de {0} para {1}? Ele baixa do GitHub, confere o arquivo (SHA-256), troca o programa e o serviço e abre de novo. Os seus jogos, saves e o login não mudam.",
              "Update GameModeSync from {0} to {1}? It downloads from GitHub, checks the file (SHA-256), replaces the program and the service and opens again. Your games, saves and sign-in don't change.",
              "¿Actualizar GameModeSync de {0} a {1}? Descarga de GitHub, comprueba el archivo (SHA-256), reemplaza el programa y el servicio y se abre de nuevo. Tus juegos, partidas y la sesión no cambian.");
            A("No Modo Desktop, fechar a janela deixa o GameModeSync perto do relógio", "In Desktop Mode, closing the window keeps GameModeSync next to the clock", "En el Modo Escritorio, cerrar la ventana deja GameModeSync junto al reloj");
            A("Sair", "Exit", "Salir");
            A("(perto do relógio)", "(next to the clock)", "(junto al reloj)");
            A("O GameModeSync continua rodando perto do relógio. Para fechar de vez: clique com o botão direito no ícone e em Sair.", "GameModeSync keeps running next to the clock. To close it completely: right-click the icon and choose Exit.", "GameModeSync sigue funcionando junto al reloj. Para cerrarlo del todo: haz clic derecho en el icono y elige Salir.");
            A("Cole aqui o caminho da pasta (ex.: %APPDATA%\\Cemu\\mlc01\\usr\\save) ou use \"Escolher pasta…\".", "Paste the folder path here (e.g. %APPDATA%\\Cemu\\mlc01\\usr\\save) or use \"Choose folder…\".", "Pega aquí la ruta de la carpeta (ej.: %APPDATA%\\Cemu\\mlc01\\usr\\save) o usa \"Elegir carpeta…\".");
            A("Caminho: {0}", "Path: {0}", "Ruta: {0}");
            A("A pasta existe e está vazia.", "The folder exists and is empty.", "La carpeta existe y está vacía.");
            A("Ligar \"{0}\" a uma pasta deste aparelho", "Link \"{0}\" to a folder on this device", "Vincular \"{0}\" a una carpeta de este dispositivo");
            A("Escolha (ou cole) a pasta de saves deste jogo NESTE aparelho. Se ela já tiver save diferente do da nuvem, eu pergunto qual fica (nada é apagado). Se estiver vazia, o da nuvem é baixado para ela.",
              "Choose (or paste) this game's save folder on THIS device. If it already has a save different from the cloud's, I'll ask which one stays (nothing is deleted). If it's empty, the cloud's is downloaded into it.",
              "Elige (o pega) la carpeta de partidas de este juego en ESTE dispositivo. Si ya tiene una partida distinta de la de la nube, preguntaré cuál se queda (nada se borra). Si está vacía, se descarga la de la nube.");
            A("Ligar", "Link", "Vincular");

            // ---------- 0.4: procurar jogos neste PC ----------
            A("Procurar jogos neste PC", "Find games on this PC", "Buscar juegos en este PC");
            A("Procurar no PC (emuladores, Steam e jogos de PC)…", "Search this PC (emulators, Steam and PC games)…", "Buscar en el PC (emuladores, Steam y juegos de PC)…");
            A("Última procura: {0}, achou {1}.", "Last search: {0}, found {1}.", "Última búsqueda: {0}, encontró {1}.");
            A("O GameModeSync procura as pastas de saves dos emuladores, dos jogos da Steam e de milhares de jogos de PC. Nada é adicionado sem você clicar.",
              "GameModeSync looks for the save folders of emulators, Steam games and thousands of PC games. Nothing is added until you click.",
              "GameModeSync busca las carpetas de partidas de los emuladores, de los juegos de Steam y de miles de juegos de PC. No se añade nada sin que hagas clic.");
            A("Pastas dos jogos de PC: banco aberto Ludusavi Manifest, de Matthew T. Kennerly (mtkennerly), licença MIT. Na primeira vez ele é baixado do GitHub (cerca de 18 MB).",
              "PC game folders: the open Ludusavi Manifest database, by Matthew T. Kennerly (mtkennerly), MIT license. The first time it's downloaded from GitHub (about 18 MB).",
              "Carpetas de juegos de PC: la base abierta Ludusavi Manifest, de Matthew T. Kennerly (mtkennerly), licencia MIT. La primera vez se descarga de GitHub (unos 18 MB).");
            A("Filtrar pelo nome", "Filter by name", "Filtrar por nombre");
            A("Filtrar pelo nome:", "Filter by name:", "Filtrar por nombre:");
            A("Procurando…", "Searching…", "Buscando…");
            A("Emuladores", "Emulators", "Emuladores");
            A("Jogos da Steam", "Steam games", "Juegos de Steam");
            A("Outros jogos de PC", "Other PC games", "Otros juegos de PC");
            A("Nada encontrado.", "Nothing found.", "No se encontró nada.");
            A("Steam Cloud ligado neste jogo: usar junto com o GameModeSync pode dar conflito.", "Steam Cloud is on for this game: using it together with GameModeSync can cause conflicts.", "Steam Cloud está activado en este juego: usarlo junto con GameModeSync puede causar conflictos.");
            A("Já está no GameModeSync", "Already in GameModeSync", "Ya está en GameModeSync");
            A("Ligar ao da nuvem", "Link to the cloud one", "Vincular al de la nube");
            A("Adicionar", "Add", "Añadir");
            A("Baixando o banco de jogos (Ludusavi)…", "Downloading the games database (Ludusavi)…", "Descargando la base de juegos (Ludusavi)…");
            A("Lendo o banco de jogos…", "Reading the games database…", "Leyendo la base de juegos…");
            A("Procurando emuladores…", "Looking for emulators…", "Buscando emuladores…");
            A("Procurando jogos da Steam…", "Looking for Steam games…", "Buscando juegos de Steam…");
            A("Procurando saves de {0} jogos de PC (banco Ludusavi)…", "Looking for saves of {0} PC games (Ludusavi database)…", "Buscando partidas de {0} juegos de PC (base Ludusavi)…");
            A("Procura de jogos neste PC: achou {0}.", "Game search on this PC: found {0}.", "Búsqueda de juegos en este PC: encontró {0}.");
            A("(sem o banco Ludusavi: só emuladores e Steam)", "(without the Ludusavi database: only emulators and Steam)", "(sin la base Ludusavi: solo emuladores y Steam)");
            A("Achou {0}.", "Found {0}.", "Encontró {0}.");
            A("Não consegui procurar: {0}", "Couldn't search: {0}", "No pude buscar: {0}");
            A("Não consegui baixar o banco de jogos do Ludusavi: {0}", "Couldn't download the Ludusavi games database: {0}", "No pude descargar la base de juegos de Ludusavi: {0}");
            A("o banco de jogos veio incompleto", "the games database arrived incomplete", "la base de juegos llegó incompleta");
            A("Pode dar conflito, porque o Steam Cloud está ativo neste jogo.\n\nA Steam e o GameModeSync vão cuidar do mesmo save. Se um aparelho estiver desatualizado, os dois podem trocar o save ao mesmo tempo. O mais seguro é desligar o Steam Cloud deste jogo na Steam (Propriedades → Geral) ou usar só um dos dois.\n\nAdicionar \"{0}\" mesmo assim?",
              "This may cause conflicts, because Steam Cloud is active for this game.\n\nSteam and GameModeSync will both look after the same save. If a device is out of date, both may replace the save at the same time. The safest option is to turn off Steam Cloud for this game in Steam (Properties → General) or use only one of the two.\n\nAdd \"{0}\" anyway?",
              "Puede haber conflictos, porque Steam Cloud está activo en este juego.\n\nSteam y GameModeSync van a cuidar la misma partida. Si un dispositivo está desactualizado, los dos pueden reemplazar la partida al mismo tiempo. Lo más seguro es desactivar Steam Cloud para este juego en Steam (Propiedades → General) o usar solo uno de los dos.\n\n¿Añadir \"{0}\" de todos modos?");
            A("\"{0}\" já está na nuvem (veio de outro aparelho). Ligar a esta pasta?\n{1}\n\nSe o save daqui for diferente do da nuvem, eu pergunto qual fica (nada é apagado).",
              "\"{0}\" is already in the cloud (it came from another device). Link it to this folder?\n{1}\n\nIf the save here is different from the cloud's, I'll ask which one stays (nothing is deleted).",
              "\"{0}\" ya está en la nube (vino de otro dispositivo). ¿Vincularlo a esta carpeta?\n{1}\n\nSi la partida de aquí es distinta de la de la nube, preguntaré cuál se queda (nada se borra).");

            A("Créditos: as pastas de saves dos jogos de PC vêm do Ludusavi Manifest, de Matthew T. Kennerly (mtkennerly), licença MIT. Obrigado!", "Credits: the save folders of PC games come from the Ludusavi Manifest, by Matthew T. Kennerly (mtkennerly), MIT license. Thank you!", "Créditos: las carpetas de partidas de los juegos de PC vienen del Ludusavi Manifest, de Matthew T. Kennerly (mtkennerly), licencia MIT. ¡Gracias!");

            // ---------- 0.5: detalhes do jogo ----------
            A("Detalhes…", "Details…", "Detalles…");
            A("Detalhes de {0}", "Details of {0}", "Detalles de {0}");
            A("Detalhes", "Details", "Detalles");
            A("Estado da sincronização", "Sync status", "Estado de la sincronización");
            A("Na nuvem: {0} em {1} arquivo(s).", "In the cloud: {0} in {1} file(s).", "En la nube: {0} en {1} archivo(s).");
            A("Enviado por último por {0}, {1} ({2})", "Last uploaded by {0}, {1} ({2})", "Subido por última vez por {0}, {1} ({2})");
            A("automático", "automatic", "automático");
            A("manual", "manual", "manual");
            A("O que mudou neste aparelho desde a última sincronização:", "What changed on this device since the last sync:", "Lo que cambió en este dispositivo desde la última sincronización:");
            A("Conferir de novo", "Check again", "Comprobar de nuevo");
            A("Pasta em cada aparelho", "Folder on each device", "Carpeta en cada dispositivo");
            A("Dá para anotar daqui a pasta deste jogo nos outros aparelhos (até num que ainda não usa o GameModeSync, pelo nome). Quando o GameModeSync abrir lá, o jogo já aparece com a pasta pronta para ligar. Pode usar %APPDATA% e afins.",
              "From here you can write down this game's folder on your other devices (even one that doesn't use GameModeSync yet, by name). When GameModeSync opens there, the game already shows up with the folder ready to link. You can use %APPDATA% and the like.",
              "Desde aquí puedes anotar la carpeta de este juego en los otros dispositivos (incluso en uno que aún no usa GameModeSync, por el nombre). Cuando GameModeSync se abra allí, el juego ya aparece con la carpeta lista para vincular. Puedes usar %APPDATA% y similares.");
            A("Trocar pasta…", "Change folder…", "Cambiar carpeta…");
            A("Ligar…", "Link…", "Vincular…");
            A("não ligado", "not linked", "no vinculado");
            A("(ainda não usa o GameModeSync)", "(doesn't use GameModeSync yet)", "(aún no usa GameModeSync)");
            A("ligado lá", "linked there", "vinculado allí");
            A("anotada por {0}", "written down by {0}", "anotada por {0}");
            A("Aparelho que ainda não usa o GameModeSync (ex.: steamdeck, celular):", "Device that doesn't use GameModeSync yet (e.g. steamdeck, phone):", "Dispositivo que aún no usa GameModeSync (ej.: steamdeck, celular):");
            A("Nome do aparelho", "Device name", "Nombre del dispositivo");
            A("Pasta de saves lá", "Save folder there", "Carpeta de partidas allí");
            A("Anotar", "Save", "Anotar");
            A("Esse aparelho já aparece na lista acima: use o campo dele.", "That device is already in the list above: use its field.", "Ese dispositivo ya aparece en la lista de arriba: usa su campo.");
            A("Escreva o nome do aparelho.", "Type the device name.", "Escribe el nombre del dispositivo.");
            A("Para este aparelho, use \"Ligar\" ou \"Trocar pasta\".", "For this device, use \"Link\" or \"Change folder\".", "Para este dispositivo, usa \"Vincular\" o \"Cambiar carpeta\".");
            A("Esse aparelho já ligou este jogo a uma pasta. Para trocar, use o GameModeSync nele.", "That device already linked this game to a folder. To change it, use GameModeSync on it.", "Ese dispositivo ya vinculó este juego a una carpeta. Para cambiarla, usa GameModeSync en él.");
            A("Pasta anotada para o aparelho \"{0}\": {1}", "Folder written down for device \"{0}\": {1}", "Carpeta anotada para el dispositivo \"{0}\": {1}");
            A("Outro aparelho já anotou a pasta deste jogo aqui: {0}", "Another device already wrote down this game's folder here: {0}", "Otro dispositivo ya anotó la carpeta de este juego aquí: {0}");
            A("Ligar à pasta anotada…", "Link to the written-down folder…", "Vincular a la carpeta anotada…");
            A("Versões na nuvem", "Versions in the cloud", "Versiones en la nube");
            A("A nuvem guarda as últimas {0}; as marcadas com ★ \"guardar para sempre\" não entram na conta e nunca saem sozinhas (até {1}).",
              "The cloud keeps the last {0}; the ones marked ★ \"keep forever\" don't count and never leave on their own (up to {1}).",
              "La nube guarda las últimas {0}; las marcadas con ★ \"guardar para siempre\" no cuentan y nunca se van solas (hasta {1}).");
            A("Atual", "Current", "Actual");
            A("O que mudou", "What changed", "Qué cambió");
            A("Da versão {0} para a {1}:", "From version {0} to {1}:", "De la versión {0} a la {1}:");
            A("Nenhum arquivo mudou.", "No file changed.", "Ningún archivo cambió.");
            A("{0} mudado(s): {1}", "{0} changed: {1}", "{0} cambiado(s): {1}");
            A("{0} novo(s): {1}", "{0} new: {1}", "{0} nuevo(s): {1}");
            A("{0} que sumiu(ram): {1}", "{0} removed: {1}", "{0} que desapareció(eron): {1}");
            A(" e mais {0}", " and {0} more", " y {0} más");
            A("Guardar para sempre", "Keep forever", "Guardar para siempre");
            A("Tirar do \"para sempre\"", "Remove from \"forever\"", "Quitar de \"para siempre\"");
            A("Já tem {0} versões guardadas para sempre. Tire uma antes.", "There are already {0} versions kept forever. Remove one first.", "Ya hay {0} versiones guardadas para siempre. Quita una antes.");
            A("Nota…", "Note…", "Nota…");
            A("Nota da versão {0}", "Note for version {0}", "Nota de la versión {0}");
            A("Ex.: \"antes do chefe final\" (até 200 letras; vazio apaga a nota):", "E.g. \"before the final boss\" (up to 200 characters; empty removes the note):", "Ej.: \"antes del jefe final\" (hasta 200 letras; vacío borra la nota):");
            A("Cópias de segurança neste aparelho", "Backups on this device", "Copias de seguridad en este dispositivo");
            A("Nenhuma ainda: o GameModeSync faz uma cópia antes de trocar o save deste aparelho.", "None yet: GameModeSync makes a copy before replacing this device's save.", "Ninguna aún: GameModeSync hace una copia antes de reemplazar la partida de este dispositivo.");
            A("Este jogo tem {0} cópia(s) que dá para voltar. Voltar uma cópia sobrescreve o save deste aparelho (antes guardando o de agora) e envia como a versão mais nova.",
              "This game has {0} backup(s) you can restore. Restoring a backup overwrites this device's save (keeping the current one first) and uploads it as the newest version.",
              "Este juego tiene {0} copia(s) que se pueden restaurar. Restaurar una copia sobrescribe la partida de este dispositivo (guardando antes la actual) y la sube como la versión más nueva.");
            A("Voltar esta cópia", "Restore this backup", "Restaurar esta copia");
            A("Voltar a cópia de {0} ({1})?\n\nO save de agora deste aparelho é guardado numa cópia nova antes, e a cópia escolhida vai para a nuvem como versão nova.",
              "Restore the backup from {0} ({1})?\n\nThis device's current save is kept in a new backup first, and the chosen backup goes to the cloud as a new version.",
              "¿Restaurar la copia de {0} ({1})?\n\nLa partida actual de este dispositivo se guarda antes en una copia nueva, y la copia elegida va a la nube como versión nueva.");
            A("Essa cópia não existe mais.", "That backup no longer exists.", "Esa copia ya no existe.");
            A("Essa cópia não tem save (está vazia ou em branco).", "That backup has no save (it's empty or blank).", "Esa copia no tiene partida (está vacía o en blanco).");
            A("A cópia voltou para este aparelho e foi enviada como versão nova para todos os aparelhos.", "The backup was restored on this device and sent as a new version to every device.", "La copia se restauró en este dispositivo y se envió como versión nueva a todos los dispositivos.");
            A("Histórico neste aparelho", "History on this device", "Historial en este dispositivo");
            A("Nada ainda.", "Nothing yet.", "Nada aún.");
            A("Tipo", "Type", "Tipo");
            A("Automático?", "Automatic?", "¿Automático?");
            A("Quando", "When", "Cuándo");
            A("Enviado", "Uploaded", "Subido");
            A("Baixado", "Downloaded", "Descargado");
            A("versão {0} · de {1} · {2} arquivo(s), {3}", "version {0} · from {1} · {2} file(s), {3}", "versión {0} · de {1} · {2} archivo(s), {3}");
            A("Não consegui anotar no histórico: {0}", "Couldn't write to the history: {0}", "No pude anotar en el historial: {0}");
            A("o save mudou", "the save changed", "la partida cambió");
            A("conflito: ficou com o deste aparelho", "conflict: kept this device's", "conflicto: se quedó con la de este dispositivo");
            A("ficou com o da nuvem", "kept the cloud's", "se quedó con la de la nube");
            A("conflito: guardou os dois", "conflict: kept both", "conflicto: guardó las dos");
            A("a nuvem tinha um save mais novo", "the cloud had a newer save", "la nube tenía una partida más nueva");
            A("voltou para a versão {0}", "went back to version {0}", "volvió a la versión {0}");
            A("voltou uma cópia de segurança", "restored a backup", "restauró una copia de seguridad");
            A("antes de baixar", "before downloading", "antes de descargar");
            A("conflito (nunca é apagada sozinha)", "conflict (never deleted automatically)", "conflicto (nunca se borra sola)");
            A("antes de voltar uma versão", "before going back to a version", "antes de volver a una versión");
            A("antes de voltar uma cópia", "before restoring a backup", "antes de restaurar una copia");

            // ---------- 0.5.1: app desatualizado ----------
            A("App desatualizado", "App out of date", "App desactualizada");
            A("App desatualizado: a sincronização está parada", "App out of date: syncing is paused", "App desactualizada: la sincronización está detenida");
            A("Este app está desatualizado: já saiu a versão {0}", "This app is out of date: version {0} is out", "Esta app está desactualizada: ya salió la versión {0}");
            A("Não dá para sincronizar: o aparelho \"{0}\" usa o GameModeSync {1} e este está no {2}. Atualize este aparelho (Configurações → Procurar atualização).",
              "Can't sync: the device \"{0}\" uses GameModeSync {1} and this one is on {2}. Update this device (Settings → Check for updates).",
              "No se puede sincronizar: el dispositivo \"{0}\" usa GameModeSync {1} y este está en la {2}. Actualiza este dispositivo (Configuración → Buscar actualización).");
            A("Não dá para sincronizar \"{0}\": ele foi gravado pelo GameModeSync {1} e este aparelho está no {2}. Atualize este aparelho.",
              "Can't sync \"{0}\": it was saved by GameModeSync {1} and this device is on {2}. Update this device.",
              "No se puede sincronizar \"{0}\": lo guardó GameModeSync {1} y este dispositivo está en la {2}. Actualiza este dispositivo.");
            A("Este aparelho está com o GameModeSync mais velho: ele não sincroniza até atualizar.", "This device has an older GameModeSync: it won't sync until it's updated.", "Este dispositivo tiene un GameModeSync más antiguo: no sincroniza hasta actualizarse.");
            A("Este aparelho tem o GameModeSync mais novo: atualize ESTE aparelho para voltar a sincronizar.", "This device has a newer GameModeSync: update THIS device to sync again.", "Este dispositivo tiene un GameModeSync más nuevo: actualiza ESTE dispositivo para volver a sincronizar.");

            // ---------- 0.5.1: vistoria geral ----------
            A("Vistoria geral", "Full check", "Revisión general");
            A("Vistoria geral: conferindo todos os jogos…", "Full check: checking every game…", "Revisión general: revisando todos los juegos…");
            A("Vistoria geral: {0} em dia, {1} enviado(s), {2} baixado(s), {3} com problema.", "Full check: {0} up to date, {1} uploaded, {2} downloaded, {3} with problems.", "Revisión general: {0} al día, {1} subido(s), {2} descargado(s), {3} con problemas.");
            A("Conferi de novo todos os jogos deste aparelho (inclusive os com automático): reli a nuvem e as pastas, confirmei que os arquivos estão na nuvem e sincronizei o que estava pendente.",
              "I checked every game on this device again (including the automatic ones): I re-read the cloud and the folders, confirmed the files are in the cloud and synced whatever was pending.",
              "Revisé de nuevo todos los juegos de este dispositivo (incluidos los automáticos): releí la nube y las carpetas, confirmé que los archivos están en la nube y sincronicé lo que estaba pendiente.");
            A("Em dia e conferido: os {0} arquivo(s) daqui são iguais aos da nuvem (versão {1}).", "Up to date and checked: the {0} file(s) here match the cloud (version {1}).", "Al día y revisado: los {0} archivo(s) de aquí son iguales a los de la nube (versión {1}).");
            A("Falta na nuvem o arquivo da(s) versão(ões) {0}. Sincronize de um aparelho que tenha o save certo para enviar de novo.", "The cloud is missing the file of version(s) {0}. Sync from a device that has the right save to upload it again.", "Falta en la nube el archivo de la(s) versión(es) {0}. Sincroniza desde un dispositivo que tenga la partida correcta para subirla de nuevo.");
            A("Não está neste aparelho (nada a conferir aqui).", "Not on this device (nothing to check here).", "No está en este dispositivo (nada que revisar aquí).");
            A("Sincronizado agora", "Synced now", "Sincronizado ahora");

            // ---------- 0.6: mais seguro ----------
            A("Vai juntar", "Will merge", "Se combinará");
            A("Manual: precisa juntar", "Manual: needs merge", "Manual: hay que combinar");
            A("Mudou aqui e em {0}, mas em arquivos DIFERENTES: vai juntar os dois sozinho (com cópia antes).", "Changed here and on {0}, but in DIFFERENT files: both will be merged automatically (with a backup first).", "Cambió aquí y en {0}, pero en archivos DISTINTOS: se combinarán solos (con copia antes).");
            A("Juntou: trouxe {0} arquivo(s) de {1}, manteve os daqui e enviou o resultado como versão nova.", "Merged: brought {0} file(s) from {1}, kept the ones here and uploaded the result as a new version.", "Combinado: trajo {0} archivo(s) de {1}, mantuvo los de aquí y subió el resultado como versión nueva.");
            A("\"{0}\": juntou {1} arquivo(s) que mudaram em {2} com os que mudaram aqui", "\"{0}\": merged {1} file(s) changed on {2} with the ones changed here", "\"{0}\": combinó {1} archivo(s) que cambiaron en {2} con los que cambiaron aquí");
            A("juntou com o de outro aparelho", "merged with another device's", "combinado con el de otro dispositivo");
            A("antes de juntar", "before merging", "antes de combinar");
            A("Save estranho: confira", "Odd save: check it", "Partida extraña: revísala");
            A("O save ficou muito menor que antes (de {0} para {1}).", "The save got much smaller than before (from {0} to {1}).", "La partida quedó mucho más pequeña que antes (de {0} a {1}).");
            A("Sumiram muitos arquivos do save (de {0} para {1}).", "Many save files disappeared (from {0} to {1}).", "Desaparecieron muchos archivos de la partida (de {0} a {1}).");
            A("Por segurança não enviei sozinho. Se estiver certo, use \"Enviar mesmo assim\".", "For safety I didn't upload it automatically. If it's right, use \"Upload anyway\".", "Por seguridad no lo subí solo. Si está bien, usa \"Subir de todos modos\".");
            A("Enviar mesmo assim", "Upload anyway", "Subir de todos modos");
            A("\"{0}\": {1}", "\"{0}\": {1}", "\"{0}\": {1}");
            A("Como este aparelho sincroniza este jogo:", "How this device syncs this game:", "Cómo sincroniza este dispositivo este juego:");
            A("Enviar e baixar (normal)", "Upload and download (normal)", "Subir y descargar (normal)");
            A("Só enviar (backup deste aparelho)", "Upload only (backup of this device)", "Solo subir (copia de este dispositivo)");
            A("Só baixar (este aparelho só recebe)", "Download only (this device only receives)", "Solo descargar (este dispositivo solo recibe)");
            A("Só enviar: nunca baixa (bom para guardar o save de um aparelho). Só baixar: nunca envia; antes de trocar, o save daqui vai para as cópias.",
              "Upload only: never downloads (good for backing up a device's save). Download only: never uploads; before replacing, the save here goes to the backups.",
              "Solo subir: nunca descarga (bueno para guardar la partida de un dispositivo). Solo descargar: nunca sube; antes de reemplazar, la partida de aquí va a las copias.");
            A("Só baixar: as mudanças deste aparelho não são enviadas.", "Download only: this device's changes aren't uploaded.", "Solo descargar: los cambios de este dispositivo no se suben.");
            A("Só baixar: o save daqui é guardado numa cópia antes.", "Download only: the save here is kept in a backup first.", "Solo descargar: la partida de aquí se guarda antes en una copia.");
            A("Só enviar: este aparelho não baixa da nuvem.", "Upload only: this device doesn't download from the cloud.", "Solo subir: este dispositivo no descarga de la nube.");
            A("Só enviar: o save daqui vai por cima do da nuvem (o outro continua nas versões).", "Upload only: the save here replaces the cloud's (the other one stays in the versions).", "Solo subir: la partida de aquí reemplaza la de la nube (la otra sigue en las versiones).");
            A("Sincronizar o jogo assim que o emulador fechar (e avisar se ele abrir com save mais novo na nuvem)", "Sync the game as soon as the emulator closes (and warn if it opens with a newer save in the cloud)", "Sincronizar el juego en cuanto se cierre el emulador (y avisar si se abre con una partida más nueva en la nube)");
            A("O {0} abriu, mas a nuvem tem um save mais novo de \"{1}\". Feche o emulador, espere sincronizar e abra de novo.", "{0} opened, but the cloud has a newer save of \"{1}\". Close the emulator, wait for the sync and open it again.", "{0} se abrió, pero la nube tiene una partida más nueva de \"{1}\". Cierra el emulador, espera a que se sincronice y ábrelo de nuevo.");
            A("Sincronizado ao fechar o emulador.", "Synced when the emulator closed.", "Sincronizado al cerrar el emulador.");
            A("\"{0}\": sincronizado ao fechar o emulador. {1}", "\"{0}\": synced when the emulator closed. {1}", "\"{0}\": sincronizado al cerrar el emulador. {1}");
            A("Não aparece há {0} dias: se não usa mais este aparelho, dá para tirar da lista.", "Not seen for {0} days: if you don't use this device anymore, you can remove it from the list.", "No aparece hace {0} días: si ya no usas este dispositivo, puedes quitarlo de la lista.");
            A("Tirar da lista…", "Remove from list…", "Quitar de la lista…");
            A("Tirar \"{0}\" da lista de aparelhos?\n\nSó some da lista e das pastas dos jogos. Nenhum save nem versão é apagado. Se esse aparelho abrir o GameModeSync de novo, ele volta.",
              "Remove \"{0}\" from the device list?\n\nIt only disappears from the list and from the games' folders. No save or version is deleted. If that device opens GameModeSync again, it comes back.",
              "¿Quitar \"{0}\" de la lista de dispositivos?\n\nSolo desaparece de la lista y de las carpetas de los juegos. No se borra ninguna partida ni versión. Si ese dispositivo vuelve a abrir GameModeSync, regresa.");
            A("Este aparelho não pode ser tirado daqui.", "This device can't be removed from here.", "Este dispositivo no se puede quitar desde aquí.");
            A("Aparelho tirado da lista: {0}", "Device removed from the list: {0}", "Dispositivo quitado de la lista: {0}");

            // ---------- 0.6.1: save chega em segundos, programa automático ----------
            A("Chegou save novo de outro aparelho: sincronizando agora.", "A new save arrived from another device: syncing now.", "Llegó una partida nueva de otro dispositivo: sincronizando ahora.");
            A("Não consegui descobrir o programa dos jogos: {0}", "Couldn't find out the games' programs: {0}", "No pude descubrir el programa de los juegos: {0}");
            A("Programa do emulador ou do jogo (o GameModeSync descobre sozinho quando consegue; pode trocar). Com ele aberto o save não é trocado, e quando ele fecha o save é enviado na hora. Vários: separe por vírgula.",
              "Emulator or game program (GameModeSync finds it by itself when it can; you can change it). While it's open the save isn't replaced, and when it closes the save is uploaded right away. Several: separate with commas.",
              "Programa del emulador o del juego (GameModeSync lo descubre solo cuando puede; puedes cambiarlo). Mientras esté abierto la partida no se reemplaza, y al cerrarse se sube al momento. Varios: sepáralos con comas.");
            A("\"{0}\": programa descoberto sozinho: {1}", "\"{0}\": program found automatically: {1}", "\"{0}\": programa descubierto solo: {1}");

            // ---------- 0.7: só o que mudou ----------
            A("— só {0} mudaram ({1})", "— only {0} changed ({1})", "— solo cambiaron {0} ({1})");
            A("O save mudou enquanto eu enviava (o jogo ainda está gravando?). Tento de novo na próxima vez.", "The save changed while I was uploading (is the game still writing?). I'll try again next time.", "La partida cambió mientras la subía (¿el juego sigue guardando?). Lo intento de nuevo la próxima vez.");
            A("a versão não diz onde estão os arquivos.", "the version doesn't say where its files are.", "la versión no dice dónde están sus archivos.");

            // ---------- 0.8: 3DS pela rede ----------
            A(" ou ", " or ", " o ");
            A("3DS pela rede (Wi-Fi de casa)", "3DS over the network (home Wi-Fi)", "3DS por la red (Wi-Fi de casa)");
            A("Aparelho pareado: {0}", "Device paired: {0}", "Dispositivo emparejado: {0}");
            A("Aparelhos pareados:", "Paired devices:", "Dispositivos emparejados:");
            A("Endereço: {0}   ·   Porta: {1}   ·   Código: {2} (vale 10 min)", "Address: {0}   ·   Port: {1}   ·   Code: {2} (valid for 10 min)", "Dirección: {0}   ·   Puerto: {1}   ·   Código: {2} (vale 10 min)");
            A("Escolha primeiro onde guardar os saves no GameModeSync.", "First choose where to keep your saves in GameModeSync.", "Primero elige dónde guardar las partidas en GameModeSync.");
            A("Ligar o servidor da rede de casa (para o 3DS conversar com o GameModeSync)", "Turn on the home network server (so the 3DS can talk to GameModeSync)", "Activar el servidor de la red de casa (para que la 3DS hable con GameModeSync)");
            A("Novo código", "New code", "Código nuevo");
            A("Não consegui abrir a porta {0} ({1}). Outra coisa pode estar usando: troque a porta.", "Couldn't open port {0} ({1}). Something else may be using it: change the port.", "No pude abrir el puerto {0} ({1}). Puede que otra cosa lo esté usando: cambia el puerto.");
            A("Não consegui mostrar \"{0}\": {1}", "Couldn't show \"{0}\": {1}", "No pude mostrar \"{0}\": {1}");
            A("O GameModeSync ainda não tem o jogo do 3DS: adicione o Azahar ou o Citra (Jogos → Procurar jogos neste PC).", "GameModeSync doesn't have the 3DS game yet: add Azahar or Citra (Games → Find games on this PC).", "GameModeSync aún no tiene el juego de la 3DS: añade Azahar o Citra (Juegos → Buscar juegos en este PC).");
            A("O app GameModeSync do 3DS manda o save que você exportou no Checkpoint DIRETO para a nuvem; o Azahar/Citra dos PCs baixa de lá. Para jogar no 3DS, você puxa o save mais novo pelo próprio app do 3DS.",
              "The GameModeSync 3DS app sends the save you exported in Checkpoint STRAIGHT to the cloud; Azahar/Citra on your PCs download it from there. To play on the 3DS, you pull the newest save with the 3DS app itself.",
              "La app GameModeSync de la 3DS manda la partida que exportaste en Checkpoint DIRECTO a la nube; Azahar/Citra de los PC la descargan de allí. Para jugar en la 3DS, traes la partida más nueva con la propia app de la 3DS.");
            A("O servidor não está ligado.", "The server isn't on.", "El servidor no está activado.");
            A("Os saves do 3DS vão para o jogo \"{0}\" da nuvem.", "3DS saves go to the cloud game \"{0}\".", "Las partidas de la 3DS van al juego \"{0}\" de la nube.");
            A("Outro programa (GameModeHub ou outra janela) está cuidando do automático: o servidor liga só nele.", "Another program (GameModeHub or another window) is handling automatic sync: the server only runs there.", "Otro programa (GameModeHub u otra ventana) se encarga del automático: el servidor solo se activa allí.");
            A("Porta", "Port", "Puerto");
            A("Porta (troque só se der erro):", "Port (change it only if there's an error):", "Puerto (cámbialo solo si da error):");
            A("RECUSEI enviar: os arquivos recebidos estão em branco e a nuvem tem save com conteúdo.", "REFUSED to upload: the received files are blank and the cloud has a save with content.", "ME NEGUÉ a subir: los archivos recibidos están en blanco y la nube tiene una partida con contenido.");
            A("Rede: {0}", "Network: {0}", "Red: {0}");
            A("Salvar porta", "Save port", "Guardar puerto");
            A("Servidor da rede de casa ligado na porta {0}", "Home network server on at port {0}", "Servidor de la red de casa activado en el puerto {0}");
            A("Servidor ligado. No 3DS, abra o app e pareie com:", "Server on. On the 3DS, open the app and pair with:", "Servidor activado. En la 3DS, abre la app y empareja con:");
            A("Tirar", "Remove", "Quitar");
            A("Tirar o pareamento de \"{0}\"? Ele vai precisar parear de novo com um código.", "Remove the pairing of \"{0}\"? It will need to pair again with a code.", "¿Quitar el emparejamiento de \"{0}\"? Tendrá que emparejarse de nuevo con un código.");
            A("Use um número de 1024 a 65535.", "Use a number from 1024 to 65535.", "Usa un número del 1024 al 65535.");
            A("\"{0}\": {1} arquivo(s) recebidos de {2} foram direto para a nuvem (versão {3})", "\"{0}\": {1} file(s) received from {2} went straight to the cloud (version {3})", "\"{0}\": {1} archivo(s) recibidos de {2} fueron directo a la nube (versión {3})");
            A("arquivo não existe", "file doesn't exist", "el archivo no existe");
            A("arquivo vazio", "empty file", "archivo vacío");
            A("arquivos demais neste save", "too many files in this save", "demasiados archivos en esta partida");
            A("código incorreto", "wrong code", "código incorrecto");
            A("esse jogo não tem save na nuvem", "that game has no save in the cloud", "ese juego no tiene partida en la nube");
            A("jogo não encontrado", "game not found", "juego no encontrado");
            A("jogo não encontrado: abra o jogo uma vez no Azahar ou no Citra (e deixe sincronizar) para a pasta do save existir", "game not found: open the game once in Azahar or Citra (and let it sync) so the save folder exists", "juego no encontrado: abre el juego una vez en Azahar o Citra (y deja que se sincronice) para que exista la carpeta de la partida");
            A("muitas tentativas, espere 1 minuto", "too many attempts, wait 1 minute", "demasiados intentos, espera 1 minuto");
            A("nenhum arquivo recebido", "no file received", "no se recibió ningún archivo");
            A("nome de arquivo inválido", "invalid file name", "nombre de archivo no válido");
            A("não autorizado: pareie de novo", "not authorized: pair again", "no autorizado: empareja de nuevo");
            A("origem bloqueada", "origin blocked", "origen bloqueado");
            A("pareado {0}", "paired {0}", "emparejado {0}");
            A("pedido inválido", "invalid request", "solicitud no válida");
            A("rota não existe", "route doesn't exist", "la ruta no existe");
            A("use POST", "use POST", "usa POST");
            A("{0} foi para a nuvem (versão {1}). O Azahar/Citra dos PCs baixa sozinho.", "{0} went to the cloud (version {1}). Azahar/Citra on your PCs will download it by themselves.", "{0} fue a la nube (versión {1}). Azahar/Citra de los PC la descargan solos.");

            // ---------- 0.9.1: baixar os apps do 3DS e do Switch ----------
            A("Baixar o app do aparelho (copie para o cartão de memória dele):", "Download the device app (copy it to its memory card):", "Descargar la app del dispositivo (cópiala a su tarjeta de memoria):");
            A("App do 3DS (.cia, FBI)", "3DS app (.cia, FBI)", "App de 3DS (.cia, FBI)");
            A("App do 3DS (.3dsx)", "3DS app (.3dsx)", "App de 3DS (.3dsx)");
            A("App do Switch (.nro)", "Switch app (.nro)", "App de Switch (.nro)");
            // ---------- 0.9: app do Linux / Steam Deck ----------
            A("Abra Configurações → Onde guardar e entre no Google Drive (faça isso no Modo Desktop: abre o navegador).", "Open Settings → Where to keep and sign in to Google Drive (do it in Desktop Mode: it opens the browser).", "Abre Configuración → Dónde guardar y entra en Google Drive (hazlo en el Modo Escritorio: abre el navegador).");
            A("Ainda não instalado", "Not installed yet", "Todavía no instalado");
            A("Atalho e serviço tirados. Os seus dados e saves continuam.", "Shortcut and service removed. Your data and saves are still there.", "Acceso directo y servicio quitados. Tus datos y saves siguen ahí.");
            A("Atualizar instalação", "Update installation", "Actualizar instalación");
            A("Automático desligado", "Automatic off", "Automático apagado");
            A("Automático: próxima verificação em {0} min {1} s", "Automatic: next check in {0} min {1} s", "Automático: próxima revisión en {0} min {1} s");
            A("Bem-vindo! Primeiro escolha onde guardar os saves.", "Welcome! First choose where to keep the saves.", "¡Bienvenido! Primero elige dónde guardar los saves.");
            A("De quantos em quantos minutos:", "Every how many minutes:", "Cada cuántos minutos:");
            A("Desinstalar", "Uninstall", "Desinstalar");
            A("Escolha a pasta do MESMO emulador. Na primeira vez o app compara os dois lados antes de trocar qualquer coisa.", "Choose the folder of the SAME emulator. The first time, the app compares both sides before changing anything.", "Elige la carpeta del MISMO emulador. La primera vez la app compara los dos lados antes de cambiar nada.");
            A("Escolher outra pasta…", "Choose another folder…", "Elegir otra carpeta…");
            A("Este jogo está na nuvem, mas não neste aparelho.", "This game is in the cloud, but not on this device.", "Este juego está en la nube, pero no en este dispositivo.");
            A("GameModeSync instalado: atalho no menu e serviço ligado (também no Modo Jogo).", "GameModeSync installed: menu shortcut and service on (also in Game Mode).", "GameModeSync instalado: acceso en el menú y servicio activado (también en el Modo Juego).");
            A("GameModeSync {0} · parte do projeto GameModeHub. Código escrito do zero.", "GameModeSync {0} · part of the GameModeHub project. Code written from scratch.", "GameModeSync {0} · parte del proyecto GameModeHub. Código escrito desde cero.");
            A("Instala o GameModeSync no menu de aplicativos e deixa o motor rodando sozinho, também no Modo Jogo (serviço do sistema). Assim o plugin do Decky funciona e os saves sincronizam ao fechar o emulador.", "Installs GameModeSync in the apps menu and keeps the engine running on its own, also in Game Mode (system service). That way the Decky plugin works and saves sync when the emulator closes.", "Instala GameModeSync en el menú de aplicaciones y deja el motor funcionando solo, también en el Modo Juego (servicio del sistema). Así el plugin de Decky funciona y los saves se sincronizan al cerrar el emulador.");
            A("Instalado e rodando", "Installed and running", "Instalado y funcionando");
            A("Instalado, mas o serviço está parado", "Installed, but the service is stopped", "Instalado, pero el servicio está detenido");
            A("Instalar", "Install", "Instalar");
            A("Instale (acima) para o plugin funcionar também no Modo Jogo.", "Install (above) so the plugin also works in Game Mode.", "Instala (arriba) para que el plugin funcione también en el Modo Juego.");
            A("Ligar a uma pasta deste aparelho", "Link to a folder on this device", "Vincular a una carpeta de este dispositivo");
            A("No Modo Jogo, aperte o botão \"…\" e abra o GameModeSync no menu do Decky: mostra cada jogo e tem Enviar agora / Baixar agora. Para instalar: Decky → Configurações → Modo desenvolvedor → Instalar plugin de um ZIP (GameModeSync-Decky.zip).", "In Game Mode, press the \"…\" button and open GameModeSync in the Decky menu: it shows each game and has Send now / Download now. To install: Decky → Settings → Developer mode → Install plugin from ZIP (GameModeSync-Decky.zip).", "En el Modo Juego, pulsa el botón \"…\" y abre GameModeSync en el menú de Decky: muestra cada juego y tiene Enviar ahora / Descargar ahora. Para instalar: Decky → Configuración → Modo desarrollador → Instalar plugin desde ZIP (GameModeSync-Decky.zip).");
            A("Não consegui ligar o serviço do GameModeSync (systemctl). O atalho foi criado.", "I couldn't turn on the GameModeSync service (systemctl). The shortcut was created.", "No pude activar el servicio de GameModeSync (systemctl). Se creó el acceso directo.");
            A("O automático está rodando pelo serviço do sistema (também no Modo Jogo).", "Automatic is running through the system service (also in Game Mode).", "El automático está funcionando por el servicio del sistema (también en el Modo Juego).");
            A("O navegador vai abrir na página do Google. Entre com a MESMA conta dos outros aparelhos e volte para cá.", "The browser will open on Google's page. Sign in with the SAME account as your other devices and come back here.", "El navegador se abrirá en la página de Google. Entra con la MISMA cuenta de los otros dispositivos y vuelve aquí.");
            A("O plugin consegue falar com o GameModeSync.", "The plugin can talk to GameModeSync.", "El plugin puede hablar con GameModeSync.");
            A("O save DESTE aparelho vai para a nuvem. O da nuvem vira versão antiga (dá para voltar). Continuar?", "THIS device's save goes to the cloud. The cloud one becomes an old version (you can go back). Continue?", "El save de ESTE dispositivo va a la nube. El de la nube pasa a versión anterior (se puede volver). ¿Continuar?");
            A("O save da NUVEM vem para este aparelho. O deste aparelho fica guardado numa cópia antes. Continuar?", "The CLOUD save comes to this device. This device's save is copied first. Continue?", "El save de la NUBE viene a este dispositivo. El de este dispositivo se guarda en una copia antes. ¿Continuar?");
            A("Onde ficam os saves de \"{0}\" neste aparelho?", "Where are the saves of \"{0}\" on this device?", "¿Dónde están los saves de \"{0}\" en este dispositivo?");
            A("Outras pastas de save achadas:", "Other save folders found:", "Otras carpetas de saves encontradas:");
            A("Pasta de saves", "Saves folder", "Carpeta de saves");
            A("Pasta de saves de \"{0}\"", "Saves folder of \"{0}\"", "Carpeta de saves de \"{0}\"");
            A("Pasta neste aparelho: {0}", "Folder on this device: {0}", "Carpeta en este dispositivo: {0}");
            A("Pastas de save achadas neste aparelho:", "Save folders found on this device:", "Carpetas de saves encontradas en este dispositivo:");
            A("Plugin do Decky", "Decky plugin", "Plugin de Decky");
            A("Se o jogo já veio de outro aparelho (aparece na lista como \"não está neste aparelho\"), use \"Ligar a uma pasta deste aparelho\" nele, em vez de adicionar de novo.", "If the game already came from another device (it shows in the list as \"not on this device\"), use \"Link to a folder on this device\" on it instead of adding it again.", "Si el juego ya vino de otro dispositivo (aparece en la lista como \"no está en este dispositivo\"), usa \"Vincular a una carpeta de este dispositivo\" en él, en vez de agregarlo de nuevo.");
            A("Sim", "Yes", "Sí");
            A("Sincronizar sozinho (nos jogos com automático ligado)", "Sync on its own (in games with automatic on)", "Sincronizar solo (en los juegos con automático activado)");
            A("Steam Deck: rodar sempre", "Steam Deck: always running", "Steam Deck: funcionar siempre");
            A("Tirar deste aparelho", "Remove from this device", "Quitar de este dispositivo");
            A("Tirar este jogo deste aparelho? Nada é apagado: os saves ficam na pasta e na nuvem.", "Remove this game from this device? Nothing is deleted: the saves stay in the folder and in the cloud.", "¿Quitar este juego de este dispositivo? No se borra nada: los saves quedan en la carpeta y en la nube.");
            A("Tirar o atalho e o serviço? Os seus dados e saves continuam.", "Remove the shortcut and the service? Your data and saves stay.", "¿Quitar el acceso directo y el servicio? Tus datos y saves siguen ahí.");
            A("Usar uma pasta…", "Use a folder…", "Usar una carpeta…");
            A("Use a MESMA conta do Google dos outros aparelhos. O login abre o navegador: faça no Modo Desktop.", "Use the SAME Google account as your other devices. Signing in opens the browser: do it in Desktop Mode.", "Usa la MISMA cuenta de Google de los otros dispositivos. El inicio de sesión abre el navegador: hazlo en el Modo Escritorio.");
            A("Versões de \"{0}\" na nuvem", "Versions of \"{0}\" in the cloud", "Versiones de \"{0}\" en la nube");
            A("Voltar a esta", "Go back to this one", "Volver a esta");
            A("Voltar para a versão {0}? O save de agora fica guardado numa cópia antes.", "Go back to version {0}? The current save is copied first.", "¿Volver a la versión {0}? El save actual se guarda en una copia antes.");
            A("atual", "current", "actual");
            A("serviço", "service", "servicio");
            // ---------- 0.9: Steam Deck (núcleo sem tela) ----------
            A("O emulador de \"{0}\" fechou: sincronizando agora.", "The emulator for \"{0}\" closed: syncing now.", "El emulador de \"{0}\" se cerró: sincronizando ahora.");
            A("Versão {0} · {1} · {2}", "Version {0} · {1} · {2}", "Versión {0} · {1} · {2}");
            A("{0} sincronizado(s), {1} com problema.", "{0} synced, {1} with problems.", "{0} sincronizado(s), {1} con problema.");
            // ---------- 0.8: R4 — Pokémon no Fulldex, o resto no melonDS ----------
            A("Cartão R4: {0} ligado sozinho a {1}", "R4 card: {0} linked automatically to {1}", "Tarjeta R4: {0} vinculado solo a {1}");
            A("Escolher a pasta…", "Choose the folder…", "Elegir la carpeta…");
            A("Ligar sozinho: Pokémon no Pokémon Fulldex, os outros jogos de DS no melonDS", "Link automatically: Pokémon to Pokémon Fulldex, other DS games to melonDS", "Vincular solo: Pokémon en Pokémon Fulldex, los otros juegos de DS en melonDS");
            A("Não achei a pasta de saves do Pokémon Fulldex.", "I couldn't find the Pokémon Fulldex saves folder.", "No encontré la carpeta de saves de Pokémon Fulldex.");
            A("Não achei a pasta de saves do melonDS.", "I couldn't find the melonDS saves folder.", "No encontré la carpeta de saves de melonDS.");
            A("Não liguei sozinho: {0}.", "Not linked automatically: {0}.", "No lo vinculé solo: {0}.");
            A("Pasta de saves do {0}", "{0} saves folder", "Carpeta de saves de {0}");
            A("Pôr o {0} no GameModeSync", "Add {0} to GameModeSync", "Poner {0} en GameModeSync");
            A("achei o melonDS, mas ele grava os saves ao lado das ROMs. No melonDS, abra Config → Path settings e escolha uma pasta só para os saves (Save files); depois volte aqui.", "I found melonDS, but it saves next to the ROMs. In melonDS, open Config → Path settings and choose a folder just for saves (Save files); then come back here.", "encontré melonDS, pero guarda los saves junto a las ROMs. En melonDS, abre Config → Path settings y elige una carpeta solo para los saves (Save files); después vuelve aquí.");
            A("há mais de um save parecido no Fulldex: escolha qual", "there's more than one similar save in Fulldex: choose which", "hay más de un save parecido en Fulldex: elige cuál");
            A("jogo de GBA: escolha onde guardar", "GBA game: choose where to keep it", "juego de GBA: elige dónde guardarlo");
            A("não achei o Pokemon Fulldex.exe neste PC.", "I couldn't find Pokemon Fulldex.exe on this PC.", "no encontré Pokemon Fulldex.exe en este PC.");
            A("não achei o melonDS neste PC. Depois de instalar, abra ele uma vez e escolha em Config → Path settings uma pasta só para os saves (Save files).", "I couldn't find melonDS on this PC. After installing, open it once and in Config → Path settings choose a folder just for saves (Save files).", "no encontré melonDS en este PC. Después de instalarlo, ábrelo una vez y en Config → Path settings elige una carpeta solo para los saves (Save files).");
            A("o Pokémon Fulldex ainda não está no GameModeSync", "Pokémon Fulldex isn't in GameModeSync yet", "Pokémon Fulldex todavía no está en GameModeSync");
            A("o melonDS ainda não está no GameModeSync", "melonDS isn't in GameModeSync yet", "melonDS todavía no está en GameModeSync");
            A("{0} save(s) ligados sozinhos (Pokémon no Fulldex, o resto no melonDS).", "{0} save(s) linked automatically (Pokémon to Fulldex, the rest to melonDS).", "{0} save(s) vinculados solos (Pokémon en Fulldex, el resto en melonDS).");
            A("{0} save(s) sem destino ainda: abra \"Saves do cartão R4\" em Configurações.", "{0} save(s) without a destination yet: open \"R4 card saves\" in Settings.", "{0} save(s) sin destino todavía: abre \"Saves de la tarjeta R4\" en Configuración.");
            A("{0}: achei a pasta {1}, mas ela ainda não está no GameModeSync.", "{0}: I found the folder {1}, but it isn't in GameModeSync yet.", "{0}: encontré la carpeta {1}, pero todavía no está en GameModeSync.");
            A("é hack ou tradução e o Fulldex ainda não tem save dele: abra o jogo uma vez no Fulldex", "it's a hack or translation and Fulldex doesn't have its save yet: open the game once in Fulldex", "es un hack o traducción y Fulldex todavía no tiene su save: abre el juego una vez en Fulldex");
            // ---------- 0.8: cartão R4 ----------
            A("A nuvem já tem esse save.", "The cloud already has this save.", "La nube ya tiene este save.");
            A("A nuvem já tinha todos os saves do cartão.", "The cloud already had all the card's saves.", "La nube ya tenía todos los saves de la tarjeta.");
            A("Ainda não está na nuvem.", "Not in the cloud yet.", "Todavía no está en la nube.");
            A("Cartão R4", "R4 card", "Tarjeta R4");
            A("Cartão R4 (microSD no leitor do PC)", "R4 card (microSD in the PC's card reader)", "Tarjeta R4 (microSD en el lector del PC)");
            A("Cartão R4: {0} trazido da nuvem; o antigo ficou guardado.", "R4 card: {0} brought from the cloud; the old one was kept.", "Tarjeta R4: {0} traído de la nube; el anterior quedó guardado.");
            A("Cartão de teste", "Test card", "Tarjeta de prueba");
            A("Cartão encontrado: {0}", "Card found: {0}", "Tarjeta encontrada: {0}");
            A("Desligar", "Unlink", "Desvincular");
            A("Esse save não existe mais na nuvem.", "This save no longer exists in the cloud.", "Este save ya no existe en la nube.");
            A("Guardar todos na nuvem agora", "Save all to the cloud now", "Guardar todos en la nube ahora");
            A("Igual no cartão e na nuvem.", "Same on the card and in the cloud.", "Igual en la tarjeta y en la nube.");
            A("Lendo o cartão e a nuvem…", "Reading the card and the cloud…", "Leyendo la tarjeta y la nube…");
            A("Ler de novo", "Read again", "Leer de nuevo");
            A("Levar para a nuvem", "Send to the cloud", "Llevar a la nube");
            A("Ligar a um save do PC", "Link to a PC save", "Vincular a un save del PC");
            A("Ligar a um save do PC…", "Link to a PC save…", "Vincular a un save del PC…");
            A("Mandar os saves do R4 para a nuvem sozinho quando o cartão entrar no PC", "Send the R4 saves to the cloud automatically when the card is inserted in the PC", "Enviar los saves del R4 a la nube solo cuando la tarjeta entre en el PC");
            A("Mudou nos dois lugares. Escolha qual vale.", "Changed in both places. Choose which one counts.", "Cambió en los dos lugares. Elige cuál vale.");
            A("Na nuvem está em branco; o cartão tem save.", "Blank in the cloud; the card has a save.", "En la nube está en blanco; la tarjeta tiene save.");
            A("Nenhum cartão do R4 no PC agora.", "No R4 card in the PC right now.", "No hay ninguna tarjeta del R4 en el PC ahora.");
            A("Nenhum save (.sav) neste cartão.", "No saves (.sav) on this card.", "No hay saves (.sav) en esta tarjeta.");
            A("Nenhum save parecido na nuvem.", "No similar save in the cloud.", "No hay ningún save parecido en la nube.");
            A("No cartão está em branco; a nuvem tem save.", "Blank on the card; the cloud has a save.", "En la tarjeta está en blanco; la nube tiene save.");
            A("Novo:", "New:", "Nuevo:");
            A("Não consegui colocar no cartão ({0}).", "Couldn't put it on the card ({0}).", "No pude ponerlo en la tarjeta ({0}).");
            A("Não consegui comparar ({0}).", "Couldn't compare ({0}).", "No pude comparar ({0}).");
            A("Não consegui gravar no cartão ({0}). O save antigo foi posto de volta.", "Couldn't write to the card ({0}). The old save was put back.", "No pude grabar en la tarjeta ({0}). El save anterior se puso de vuelta.");
            A("Não consegui guardar antes o save do cartão na nuvem ({0}). Nada foi trocado.", "Couldn't first save the card's save to the cloud ({0}). Nothing was changed.", "No pude guardar antes el save de la tarjeta en la nube ({0}). No se cambió nada.");
            A("Não consegui guardar na nuvem ({0}).", "Couldn't save to the cloud ({0}).", "No pude guardar en la nube ({0}).");
            A("Não consegui guardar o save que estava no cartão. Nada foi trocado.", "Couldn't keep the save that was on the card. Nothing was changed.", "No pude guardar el save que estaba en la tarjeta. No se cambió nada.");
            A("Não consegui ler a pasta {0} ({1}).", "Couldn't read the folder {0} ({1}).", "No pude leer la carpeta {0} ({1}).");
            A("Não consegui levar para a nuvem ({0}).", "Couldn't send it to the cloud ({0}).", "No pude llevarlo a la nube ({0}).");
            A("Não ligado a um save do PC (fica só no \"Saves do R4\").", "Not linked to a PC save (stays only in \"Saves do R4\").", "No vinculado a un save del PC (queda solo en \"Saves do R4\").");
            A("O cartão está quase cheio.", "The card is almost full.", "La tarjeta está casi llena.");
            A("O cartão já tem esse save.", "The card already has this save.", "La tarjeta ya tiene este save.");
            A("O save da NUVEM vai para o cartão. O que está no cartão fica guardado antes (na nuvem e neste PC). Continuar?", "The CLOUD save goes to the card. What's on the card is kept first (in the cloud and on this PC). Continue?", "El save de la NUBE va a la tarjeta. Lo que está en la tarjeta se guarda antes (en la nube y en este PC). ¿Continuar?");
            A("O save da nuvem está em branco: não coloco no cartão.", "The cloud save is blank: I won't put it on the card.", "El save de la nube está en blanco: no lo pongo en la tarjeta.");
            A("O save do CARTÃO vai valer e o da nuvem vira versão antiga (dá para voltar). Continuar?", "The CARD save will count and the cloud one becomes an old version (you can go back). Continue?", "El save de la TARJETA va a valer y el de la nube pasa a versión anterior (se puede volver). ¿Continuar?");
            A("O save do cartão está em branco: não mando para a nuvem.", "The card save is blank: I won't send it to the cloud.", "El save de la tarjeta está en blanco: no lo envío a la nube.");
            A("Os dois sem save ainda.", "Neither has a save yet.", "Los dos sin save todavía.");
            A("Os dois são diferentes. Escolha qual vale.", "The two are different. Choose which one counts.", "Los dos son diferentes. Elige cuál vale.");
            A("Os saves dos jogos da nuvem com nome parecido. Se o do PC ainda não estiver na nuvem, adicione antes o jogo dele (ex.: a pasta saves do RetroArch).", "Saves of cloud games with a similar name. If the PC one isn't in the cloud yet, add its game first (e.g. the RetroArch saves folder).", "Los saves de los juegos de la nube con nombre parecido. Si el del PC todavía no está en la nube, agrega antes su juego (ej.: la carpeta saves de RetroArch).");
            A("Para um save .dsv (DeSmuME), abra o jogo uma vez no emulador antes, para o arquivo existir.", "For a .dsv save (DeSmuME), open the game once in the emulator first, so the file exists.", "Para un save .dsv (DeSmuME), abre el juego una vez en el emulador antes, para que el archivo exista.");
            A("Qual save do PC é o mesmo jogo que \"{0}\"?", "Which PC save is the same game as \"{0}\"?", "¿Qué save del PC es el mismo juego que \"{0}\"?");
            A("Quando você coloca o microSD do R4 no PC, os saves de DS vão DIRETO para a nuvem (jogo \"Saves do R4\"). Ligue cada save a um save do PC (RetroArch, Fulldex...) para ele ir também para lá. Para jogar no 3DS com o save mais novo, use \"Trazer para o cartão\".", "When you put the R4's microSD in the PC, the DS saves go STRAIGHT to the cloud (game \"Saves do R4\"). Link each save to a PC save (RetroArch, Fulldex...) so it goes there too. To play on the 3DS with the newest save, use \"Bring to the card\".", "Cuando pones la microSD del R4 en el PC, los saves de DS van DIRECTO a la nube (juego \"Saves do R4\"). Vincula cada save a un save del PC (RetroArch, Fulldex...) para que vaya también allí. Para jugar en la 3DS con el save más nuevo, usa \"Traer a la tarjeta\".");
            A("Save colocado no cartão e conferido. O que estava lá ficou guardado na nuvem e neste PC.", "Save put on the card and checked. What was there was kept in the cloud and on this PC.", "Save puesto en la tarjeta y verificado. Lo que había quedó guardado en la nube y en este PC.");
            A("Save levado para a nuvem (versão {0}).", "Save sent to the cloud (version {0}).", "Save llevado a la nube (versión {0}).");
            A("Saves do cartão R4", "R4 card saves", "Saves de la tarjeta R4");
            A("Saves do cartão R4…", "R4 card saves…", "Saves de la tarjeta R4…");
            A("Trazer para o cartão", "Bring to the card", "Traer a la tarjeta");
            A("Trocar ligação…", "Change link…", "Cambiar vínculo…");
            A("Você jogou em outro lugar: a nuvem está mais nova.", "You played somewhere else: the cloud is newer.", "Jugaste en otro lugar: la nube está más nueva.");
            A("Você jogou no 3DS: o cartão está mais novo.", "You played on the 3DS: the card is newer.", "Jugaste en la 3DS: la tarjeta está más nueva.");
            A("em branco (o jogo nunca gravou)", "blank (the game never saved)", "en blanco (el juego nunca grabó)");
            A("o arquivo .dsv não tem o rodapé do DeSmuME", "the .dsv file doesn't have the DeSmuME footer", "el archivo .dsv no tiene el pie de DeSmuME");
            A("o arquivo gravado no cartão saiu diferente", "the file written to the card came out different", "el archivo grabado en la tarjeta salió diferente");
            A("o fim do save não é só preenchimento", "the end of the save isn't just padding", "el final del save no es solo relleno");
            A("o save no cartão saiu diferente", "the save on the card came out different", "el save en la tarjeta salió diferente");
            A("o save tem mais conteúdo ({0} bytes) do que cabe no outro arquivo ({1} bytes): não parece ser o mesmo jogo", "the save has more content ({0} bytes) than fits in the other file ({1} bytes): it doesn't look like the same game", "el save tiene más contenido ({0} bytes) de lo que cabe en el otro archivo ({1} bytes): no parece ser el mismo juego");
            A("{0} save(s) do cartão guardados na nuvem.", "{0} card save(s) saved to the cloud.", "{0} save(s) de la tarjeta guardados en la nube.");
            A("{0} save(s) ligados a saves do PC.", "{0} save(s) linked to PC saves.", "{0} save(s) vinculados a saves del PC.");
            A("{0} save(s) precisam de você: abra \"Saves do cartão R4\" em Configurações.", "{0} save(s) need you: open \"R4 card saves\" in Settings.", "{0} save(s) te necesitan: abre \"Saves de la tarjeta R4\" en Configuración.");
            A("{0}: levado para a nuvem.", "{0}: sent to the cloud.", "{0}: llevado a la nube.");
            // ---------- 0.8: RetroArch pela rede ----------
            A("\"{0}\": {1} arquivo(s) mudados por {2} foram direto para a nuvem (versão {3})", "\"{0}\": {1} file(s) changed by {2} went straight to the cloud (version {3})", "\"{0}\": {1} archivo(s) cambiados por {2} fueron directo a la nube (versión {3})");
            A("(criado sozinho na primeira sincronização)", "(created automatically on the first sync)", "(se crea solo en la primera sincronización)");
            A("3DS, Switch e RetroArch pela rede (Wi-Fi de casa)", "3DS, Switch and RetroArch over the network (home Wi-Fi)", "3DS, Switch y RetroArch por la red (Wi-Fi de casa)");
            A("Ainda há mudanças do RetroArch esperando ir para a nuvem. Tente daqui a pouco.", "There are still RetroArch changes waiting to go to the cloud. Try again in a moment.", "Todavía hay cambios de RetroArch esperando ir a la nube. Inténtalo en un momento.");
            A("Trocar…", "Change…", "Cambiar…");
            A("Nenhum jogo na nuvem ainda.", "No games in the cloud yet.", "Todavía no hay juegos en la nube.");
            A("Copiar endereço", "Copy address", "Copiar dirección");
            A("Endereço (URL): {0}\nUsuário: {1}\nSenha: {2}", "Address (URL): {0}\nUsername: {1}\nPassword: {2}", "Dirección (URL): {0}\nUsuario: {1}\nContraseña: {2}");
            A("Jogo da nuvem dos saves (pasta saves do RetroArch):", "Cloud game for saves (RetroArch saves folder):", "Juego de la nube de los saves (carpeta saves de RetroArch):");
            A("Jogo da nuvem dos states (pasta states do RetroArch):", "Cloud game for states (RetroArch states folder):", "Juego de la nube de los states (carpeta states de RetroArch):");
            A("Ligar o RetroArch pela rede", "Turn on RetroArch over the network", "Activar RetroArch por la red");
            A("Na \"Sincronização na nuvem\" do RetroArch (Switch, celular, Deck...), escolha WebDAV e use os dados abaixo. Os saves e states vão DIRETO para a nuvem, em dois jogos do GameModeSync; ligue esses jogos à pasta do RetroArch de cada PC para tudo ficar igual.", "In RetroArch's \"Cloud Sync\" (Switch, phone, Deck...), choose WebDAV and use the details below. Saves and states go STRAIGHT to the cloud, into two GameModeSync games; link those games to the RetroArch folder on each PC to keep everything the same.", "En la \"Sincronización en la nube\" de RetroArch (Switch, celular, Deck...), elige WebDAV y usa los datos de abajo. Los saves y states van DIRECTO a la nube, en dos juegos de GameModeSync; vincula esos juegos a la carpeta de RetroArch de cada PC para que todo quede igual.");
            A("Não consegui ler {0} ({1}).", "Couldn't read {0} ({1}).", "No pude leer {0} ({1}).");
            A("Nova senha", "New password", "Nueva contraseña");
            A("RetroArch", "RetroArch", "RetroArch");
            A("Trocar a senha do RetroArch? Os aparelhos vão precisar da senha nova.", "Change the RetroArch password? Your devices will need the new password.", "¿Cambiar la contraseña de RetroArch? Los dispositivos necesitarán la contraseña nueva.");
            A("RetroArch: muitas senhas erradas, servidor do RetroArch bloqueado por 5 minutos.", "RetroArch: too many wrong passwords, RetroArch server blocked for 5 minutes.", "RetroArch: demasiadas contraseñas incorrectas, servidor de RetroArch bloqueado por 5 minutos.");
            A("RetroArch: senha errada (confira o usuário e a senha no RetroArch).", "RetroArch: wrong password (check the username and password in RetroArch).", "RetroArch: contraseña incorrecta (revisa el usuario y la contraseña en RetroArch).");
            A("RetroArch: RECUSEI um save em branco por cima de um save com conteúdo: {0} (o save bom continua na nuvem).", "RetroArch: I REFUSED a blank save over a save with content: {0} (the good save is still in the cloud).", "RetroArch: RECHACÉ un save en blanco encima de un save con contenido: {0} (el save bueno sigue en la nube).");
            A("RetroArch: recusei um save em branco ({0}).", "RetroArch: I refused a blank save ({0}).", "RetroArch: rechacé un save en blanco ({0}).");
            A("RetroArch: o aparelho pediu para apagar {0} de {1} arquivos de \"{2}\" de uma vez. Não apaguei nada na nuvem (por segurança).", "RetroArch: the device asked to delete {0} of {1} files of \"{2}\" at once. I didn't delete anything in the cloud (for safety).", "RetroArch: el dispositivo pidió borrar {0} de {1} archivos de \"{2}\" de una vez. No borré nada en la nube (por seguridad).");
            A("RetroArch: pedido para apagar {0} saves de uma vez foi ignorado (por segurança).", "RetroArch: a request to delete {0} saves at once was ignored (for safety).", "RetroArch: se ignoró un pedido para borrar {0} saves de una vez (por seguridad).");
            A("RetroArch: não consegui mandar para a nuvem ({0}). Tento de novo depois.", "RetroArch: couldn't send to the cloud ({0}). I'll try again later.", "RetroArch: no pude enviar a la nube ({0}). Lo intento de nuevo después.");
            A("RetroArch: {0} arquivo(s) foram para a nuvem (versão {1}).", "RetroArch: {0} file(s) went to the cloud (version {1}).", "RetroArch: {0} archivo(s) fueron a la nube (versión {1}).");
            A("RetroArch: não consegui olhar a nuvem ({0}).", "RetroArch: couldn't check the cloud ({0}).", "RetroArch: no pude revisar la nube ({0}).");
            A("{0} mudança(s) do RetroArch esperando ir para a nuvem.", "{0} RetroArch change(s) waiting to go to the cloud.", "{0} cambio(s) de RetroArch esperando ir a la nube.");
            // ---------- 0.8: Switch pela rede ----------
            A("3DS e Switch pela rede (Wi-Fi de casa)", "3DS and Switch over the network (home Wi-Fi)", "3DS y Switch por la red (Wi-Fi de casa)");
            A("GameModeSync (nuvem)", "GameModeSync (cloud)", "GameModeSync (nube)");
            A("Jogo criado só na nuvem: \"{0}\"", "Game created only in the cloud: \"{0}\"", "Juego creado solo en la nube: \"{0}\"");
            A("Nintendo Switch ({0})", "Nintendo Switch ({0})", "Nintendo Switch ({0})");
            A("Nuvem, mais novo ({0})", "Cloud, newest ({0})", "Nube, la más nueva ({0})");
            A("Nuvem, versão {0} ({1})", "Cloud, version {0} ({1})", "Nube, versión {0} ({1})");
            A("Não há emulador aqui: o save está na nuvem.", "There's no emulator here: the save is in the cloud.", "Aquí no hay emulador: la partida está en la nube.");
            A("O app GameModeSync do Switch manda o save do jogo DIRETO para a nuvem (jogo \"Saves do Switch\"). Para jogar no Switch, você traz o save mais novo pelo app do Switch e restaura pelo JKSV.",
              "The GameModeSync Switch app sends the game's save STRAIGHT to the cloud (game \"Saves do Switch\"). To play on the Switch, bring the newest save with the Switch app and restore it with JKSV.",
              "La app GameModeSync del Switch manda la partida DIRECTO a la nube (juego \"Saves do Switch\"). Para jugar en el Switch, trae la partida más nueva con la app del Switch y restáurala con JKSV.");
            A("Servidor ligado. No 3DS ou no Switch, abra o app e pareie com:", "Server on. On the 3DS or the Switch, open the app and pair with:", "Servidor activado. En la 3DS o el Switch, abre la app y empareja con:");
            A("arquivo repetido: {0}", "repeated file: {0}", "archivo repetido: {0}");
            A("código de jogo inválido", "invalid game code", "código de juego no válido");
            A("envio não começado", "upload not started", "envío no iniciado");
            A("este save está em branco, não guardei", "this save is blank, I didn't keep it", "esta partida está en blanco, no la guardé");
            A("este save está vazio", "this save is empty", "esta partida está vacía");
            A("nome que o Windows não aceita: {0}", "name Windows doesn't accept: {0}", "nombre que Windows no acepta: {0}");
            A("o PC está sem espaço no disco", "the PC is out of disk space", "el PC no tiene espacio en el disco");
            A("o PC não achou este arquivo", "the PC didn't find this file", "el PC no encontró este archivo");
            A("o PC não tem este save", "the PC doesn't have this save", "el PC no tiene esta partida");
            A("o arquivo chegou diferente, tente de novo", "the file arrived different, try again", "el archivo llegó distinto, inténtalo de nuevo");
            A("o save chegou incompleto, tente de novo", "the save arrived incomplete, try again", "la partida llegó incompleta, inténtalo de nuevo");
            A("{0} foi para a nuvem (versão {1}).", "{0} went to the cloud (version {1}).", "{0} fue a la nube (versión {1}).");

            // ---------- login do Google ----------
            A("O login do Google venceu. Clique em \"Entrar no Google\" de novo.", "Your Google sign-in expired. Click \"Sign in to Google\" again.", "La sesión de Google caducó. Haz clic en \"Iniciar sesión en Google\" de nuevo.");
            A("O Google não respondeu em 5 minutos. Tente de novo.", "Google didn't answer within 5 minutes. Try again.", "Google no respondió en 5 minutos. Inténtalo de nuevo.");
            A("Nada aqui.", "Nothing here.", "Nada aquí.");
            A("Pedido estranho: ignorado.", "Strange request: ignored.", "Solicitud extraña: ignorada.");
            A("Você não autorizou. Pode fechar esta aba.", "You didn't authorize it. You can close this tab.", "No lo autorizaste. Puedes cerrar esta pestaña.");
            A("Você não autorizou o GameModeSync no Google.", "You didn't authorize GameModeSync on Google.", "No autorizaste GameModeSync en Google.");
            A("O Google recusou: {0}", "Google refused: {0}", "Google lo rechazó: {0}");
            A("Faltou o código.", "The code is missing.", "Falta el código.");
            A("Falta a permissão do Google Drive. Volte ao GameModeSync e tente de novo, marcando a caixinha.", "The Google Drive permission is missing. Go back to GameModeSync and try again, ticking the box.", "Falta el permiso de Google Drive. Vuelve a GameModeSync e inténtalo de nuevo marcando la casilla.");
            A("Você não marcou a permissão do Google Drive. Tente de novo e marque a caixinha.", "You didn't tick the Google Drive permission. Try again and tick the box.", "No marcaste el permiso de Google Drive. Inténtalo de nuevo y marca la casilla.");
            A("Pronto! O GameModeSync está conectado ao seu Google Drive. Pode fechar esta aba e voltar ao app.", "Done! GameModeSync is connected to your Google Drive. You can close this tab and go back to the app.", "¡Listo! GameModeSync está conectado a tu Google Drive. Puedes cerrar esta pestaña y volver a la app.");
            A("O Google recusou o login ({0}).", "Google refused the sign-in ({0}).", "Google rechazó el inicio de sesión ({0}).");
            A("O Google não mandou o token de longa duração. Tente de novo.", "Google didn't send the long-lived token. Try again.", "Google no envió el token de larga duración. Inténtalo de nuevo.");
            A("O Google não renovou o login ({0}).", "Google didn't renew the sign-in ({0}).", "Google no renovó la sesión ({0}).");
            A("Não achei no Google Drive: {0}", "Not found in Google Drive: {0}", "No lo encontré en Google Drive: {0}");
            A("O Google não abriu o envio.", "Google didn't start the upload.", "Google no inició la subida.");
            A("O Google Drive respondeu {0}: {1}", "Google Drive answered {0}: {1}", "Google Drive respondió {0}: {1}");
        }
    }
}
