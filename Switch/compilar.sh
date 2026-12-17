#!/bin/sh
# Uso (no msys2 do devkitPro): sh compilar.sh   -> GameModeSync-Switch.nro
export DEVKITPRO=/opt/devkitpro
make "$@"
