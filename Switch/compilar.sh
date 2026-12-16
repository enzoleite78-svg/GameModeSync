#!/bin/sh
# Uso (no msys2 do devkitPro): sh compilar.sh   -> GameModeHub-Switch.nro
export DEVKITPRO=/opt/devkitpro
make "$@"
