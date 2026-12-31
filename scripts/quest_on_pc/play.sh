#!/usr/bin/env bash
# Plays the Quest view on a Linux PC with a simulated headset (T-540, docs/godot-v3-vr.md):
#   scripts/quest_on_pc/play.sh <folder> [options] [-- arguments of the game, such as --seed=7]
# <folder> is the one of setup.sh, with the game (artifact godot-quest-on-pc) in <folder>/game.
#   --picture game|monado|null   where the picture comes from (session.py; default: game)
#   --mouse remote|capture       remote: the pointer stays free, for VNC and other remote desktops; default: a guess, which it prints
#   --screen 1920x1080           the screen's size, for the places of the windows
#   --mesa                       a graphics chip with Mesa's drivers instead of an NVIDIA card
#   --no-sound                   do not use the user's PulseAudio
#   --software                   a test without screen and graphics card: slow, plays the start by itself, pictures in the log folder
# Everything runs in bubblewrap without network; of the user's files it sees only <folder>. Exit codes: 0, 1 a fault, 2 wrong use,
# 3 it cannot start (no graphics card, no screen).
set -euo pipefail

usage() { sed -n '2,13s/^# \{0,1\}//p' "$0" >&2; exit 2; }
stop() { echo "$1" >&2; exit 3; }

[ $# -ge 1 ] && [ -d "$1" ] || usage
base="$(cd "$1" && pwd)"
here="$(cd "$(dirname "$0")" && pwd)"
shift
card=nvidia sound=1 mouse= session=() game=()
while [ $# -gt 0 ]; do
  case "$1" in
    --picture | --screen) [ $# -ge 2 ] || usage; session+=("$1" "$2"); shift ;;
    --mouse) [ $# -ge 2 ] || usage; mouse="$2"; shift ;;
    --mesa) card=mesa ;;
    --no-sound) sound=0 ;;
    --software) card=none sound=0; session+=(--software --try-out) ;;
    --) shift; game=("$@"); break ;;
    *) usage ;;
  esac
  shift
done
case "$mouse" in "" | remote | capture) ;; *) usage ;; esac
[ -e "$base/root/usr/bin/monado-service" ] || stop "No Ubuntu folder in $base: run setup.sh first."
[ -e "$base/game/HvGameQuest.x86_64" ] || stop "No game in $base/game: unpack the artifact godot-quest-on-pc there."
chmod +x "$base/game/HvGameQuest.x86_64"
logs="$base/logs/$(date +%Y-%m-%d_%H-%M-%S)"
mkdir -p "$logs" "$base/settings"

box=(--unshare-user --unshare-pid --unshare-net --new-session --die-with-parent --ro-bind "$base/root" / --proc /proc --dev /dev --tmpfs /tmp
  --dir /tmp/.X11-unix --bind "$logs" /logs --ro-bind "$base/game" /game --ro-bind "$here" /work
  --setenv PATH /usr/bin:/bin --setenv LC_ALL C.UTF-8 --chdir /tmp)

if [ "$card" = none ]; then
  box+=(--dir /tmp/settings --setenv HOME /tmp/settings) # a test must not change the player's settings
  box+=(--unshare-ipc --setenv LIBGL_ALWAYS_SOFTWARE 1)
else
  box+=(--bind "$base/settings" /settings --setenv HOME /settings)
  # The screen: the X server's socket and its key.
  number="${DISPLAY:-}"; number="${number##*:}"; number="${number%%.*}"
  socket="/tmp/.X11-unix/X$number"
  [ -n "$number" ] && [ -S "$socket" ] || stop "No X11 screen found (DISPLAY is '${DISPLAY:-}')."
  box+=(--ro-bind "$socket" "$socket" --setenv DISPLAY ":$number")
  key="${XAUTHORITY:-$HOME/.Xauthority}"
  [ -r "$key" ] && box+=(--ro-bind "$key" /tmp/xauthority --setenv XAUTHORITY /tmp/xauthority)
  [ -d /dev/dri ] || stop "No graphics card found (/dev/dri is missing)."
  box+=(--ro-bind /sys /sys --dev-bind /dev/dri /dev/dri)
fi

if [ "$card" = nvidia ]; then
  nvidia-smi -L >/dev/null 2>&1 || stop "The NVIDIA card does not answer. Is it plugged in and switched on? (--mesa uses another graphics chip.)"
  # The kernel's driver works only with its own libraries, so they come from the PC.
  box+=(--dir /tmp/nvidia)
  version="$(cat /sys/module/nvidia/version)"
  found=0
  for folder in /usr/lib/x86_64-linux-gnu /usr/lib64 /usr/lib; do
    [ -e "$folder/libGLX_nvidia.so.$version" ] || continue
    for library in "$folder"/lib*nvidia*.so.*; do box+=(--ro-bind "$library" "/tmp/nvidia/${library##*/}"); done
    found=1
    break
  done
  [ "$found" = 1 ] || stop "The libraries of NVIDIA's driver $version were not found."
  for device in /dev/nvidia*; do [ -c "$device" ] && box+=(--dev-bind "$device" "$device"); done
  # Monado (Vulkan) and the game (OpenGL) share pictures, so both must use this card, also if another chip drives the screen.
  exec 9< <(printf '{"file_format_version": "1.0.1", "ICD": {"library_path": "libGLX_nvidia.so.0", "api_version": "1.3.0"}}')
  box+=(--file 9 /tmp/nvidia_icd.json --setenv VK_DRIVER_FILES /tmp/nvidia_icd.json --setenv LD_LIBRARY_PATH /tmp/nvidia
    --setenv __NV_PRIME_RENDER_OFFLOAD 1 --setenv __GLX_VENDOR_LIBRARY_NAME nvidia)
fi

pulse="${XDG_RUNTIME_DIR:-/run/user/$(id -u)}/pulse/native"
if [ "$sound" = 1 ] && [ -S "$pulse" ]; then
  box+=(--ro-bind "$pulse" /tmp/pulse --setenv PULSE_SERVER unix:/tmp/pulse)
  cookie="${PULSE_COOKIE:-$HOME/.config/pulse/cookie}"
  [ -r "$cookie" ] && box+=(--ro-bind "$cookie" /tmp/pulse-cookie --setenv PULSE_COOKIE /tmp/pulse-cookie)
  session+=(--sound)
fi

if [ -z "$mouse" ]; then # asked here, since inside nobody sees the PC's programs
  if [ "$card" = none ]; then mouse=remote; else
    mouse="$(env -i /usr/bin/env bwrap --unshare-user --unshare-net --new-session --die-with-parent --ro-bind "$base/root" / --ro-bind /proc /proc --dev /dev \
      --ro-bind "$here" /work python3 -I -B /work/remote_mouse.py "${DISPLAY:-}" "${XRDP_SESSION:-}")" || mouse=capture
  fi
fi
session+=(--mouse "$mouse")

echo "Logs: $logs"
# session.py reads from a pipe that only this script holds open. Ctrl+C or a closed terminal closes it, and session.py then ends its
# programs in order; bwrap alone would only kill them, as it does if this script itself is killed (--die-with-parent).
again=
exec 3>&1
coproc BOX { trap '' INT HUP; exec env -i /usr/bin/env bwrap "${box[@]}" python3 -B /work/session.py --stop-with-input "${session[@]}" -- "${game[@]}" >&3 3>&-; }
box_id=$BOX_PID pipe=${BOX[1]}
trap 'again=1; exec {pipe}>&-; trap "again=1" INT TERM HUP' INT TERM HUP
while :; do
  code=0
  wait "$box_id" || code=$?
  [ -n "$again" ] || exit "$code"
  again=
done
