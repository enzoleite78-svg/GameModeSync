#!/bin/bash
# GameModeSync para Steam Deck / Linux: instala o app no menu e liga o serviço (roda também no Modo Jogo).
# Uso (no Modo Desktop, no Konsole, dentro desta pasta):   bash instalar.sh
# Nada de senha de administrador: tudo fica na sua pasta de usuário. Os saves nunca são apagados.
set -e
cd "$(dirname "$0")"
chmod +x ./GameModeSync
./GameModeSync --instalar
echo
echo "Pronto! Abra o GameModeSync pelo menu de aplicativos (categoria Utilitários)."
