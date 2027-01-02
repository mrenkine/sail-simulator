#!/bin/bash
# Runs the Linux build on a virtual screen, goes aboard and takes pictures. Fails if the game doesn't start or reports errors.
# The pictures are also printed in the log, small, as base64.
set -u
folder=$1
sudo apt-get update -qq && sudo apt-get install -y -qq xvfb xdotool imagemagick mesa-utils libgl1-mesa-dri x11-utils > /dev/null
mkdir -p pictures
game=$(find "$folder" -maxdepth 1 -type f \( -name 'SailSim' -o -name 'SailSim.x86_64' \) | head -1)
[ -n "$game" ] || { echo "::error::No game in $folder"; exit 1; }
chmod +x "$game"
export DISPLAY=:99 LANG=es_ES.UTF-8
Xvfb :99 -screen 0 1280x720x24 +extension GLX > /dev/null 2>&1 &
sleep 2
"$game" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -screen-quality Medium -force-glcore -logFile "$PWD/pictures/game.log" &
game_id=$!

picture() {
  import -window root "pictures/$1.png"
  echo "PICTURE $1 $(convert "pictures/$1.png" -resize 960x540 -quality 60 jpg:- | base64 -w0)"
}
key() { xdotool keydown "$1"; sleep "${2:-0.7}"; xdotool keyup "$1"; sleep 2; }

sleep 40
xdotool mousemove 640 360 click 1
picture 1-menu
key Return
sleep 8
picture 2-berth
key t
key m
key e 3
sleep 12
picture 3-motoring
key Escape
picture 4-menu-again
key Escape
key Tab
key Up 10
key j 2
sleep 5
picture 5-sailing-from-the-side
key j 2
picture 6-towards-the-town

kill -0 $game_id || { echo "::error::The game closed by itself."; tail -60 pictures/game.log; exit 1; }
kill $game_id
grep -n "Exception\|Shader error\|not supported\|ERROR:" pictures/game.log | sort | uniq -c | head -20
if grep -q "Exception" pictures/game.log; then echo "::error::The game reported errors."; exit 1; fi
grep -i "renderer:\|version:" pictures/game.log | head -4
