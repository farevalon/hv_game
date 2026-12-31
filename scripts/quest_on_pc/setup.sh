#!/usr/bin/env bash
# The Ubuntu folder in which the Quest view runs on a Linux PC without a headset (T-540, docs/godot-v3-vr.md).
# It needs bubblewrap (bwrap) and no administrator rights, and writes only below the folder that you name:
#   scripts/quest_on_pc/setup.sh <folder>
# Everything comes from Ubuntu's servers: the base archive is checked against the signed SHA256SUMS, the packages by apt.
# Without administrator rights dpkg cannot give files to other users, so apt only downloads the packages and dpkg-deb unpacks
# them. Their install scripts do not run; what we need of them (the linker's cache) is done at the end.
set -euo pipefail

[ $# = 1 ] || { echo "usage: $0 <folder>" >&2; exit 2; }
mkdir -p "$1"
base="$(cd "$1" && pwd)"
root="$base/root"
download="$base/download"
release="https://cdimage.ubuntu.com/ubuntu-base/releases/26.04/release"
archive="ubuntu-base-26.04.1-base-amd64.tar.gz"
keyring="/usr/share/keyrings/ubuntu-archive-keyring.gpg"
packages=(
  monado-service libopenxr1-monado libopenxr-loader1         # the simulated headset
  mesa-vulkan-drivers libgl1-mesa-dri libglx-mesa0 libegl-mesa0 libgl1 libegl1 libgles2 libglvnd0 libvulkan1
  libxcursor1 libxinerama1 libxrandr2 libxi6 libxext6 libxss1 libxkbcommon0 libxkbcommon-x11-0 # the game's window
  libpulse0 libasound2t64 libasound2-plugins libfontconfig1 libicu78 libssl3t64 libdbus-1-3 libudev1 ca-certificates
  python3 python3-pygame fonts-dejavu-core                             # the list of keys
  xvfb x11-utils xdotool imagemagick mesa-utils vulkan-tools iproute2 pulseaudio-utils # the hidden screen and tests
)

inside() { # run a command in the folder, with the network, as its "root"
  env -i /usr/bin/bwrap --unshare-user --uid 0 --gid 0 --unshare-pid --unshare-ipc --die-with-parent \
    --bind "$root" / --proc /proc --dev /dev --tmpfs /tmp --bind "$download" /download \
    --ro-bind /etc/resolv.conf /etc/resolv.conf \
    --setenv PATH /usr/sbin:/usr/bin:/sbin:/bin --setenv HOME /root --setenv LC_ALL C.UTF-8 --chdir / "$@"
}

mkdir -p "$root" "$download/debs/partial"
if [ ! -e "$root/etc/os-release" ]; then
  cd "$download"
  for file in SHA256SUMS SHA256SUMS.gpg "$archive"; do curl -sfL -o "$file" "$release/$file"; done
  gpgv --keyring "$keyring" SHA256SUMS.gpg SHA256SUMS
  sha256sum --ignore-missing -c SHA256SUMS
  tar -xzf "$archive" -C "$root" --no-same-owner --exclude='dev/*'
fi
rm -f "$root/etc/resolv.conf" && : > "$root/etc/resolv.conf"

apt=(apt-get -o APT::Sandbox::User=root -o Dir::Cache::archives=/download/debs)
inside "${apt[@]}" update -qq
# a second run: packages of the first one would be unpacked again, over newer ones
find "$download/debs" -maxdepth 1 -type f -name "*.deb" -delete
inside "${apt[@]}" install -y --no-install-recommends --download-only "${packages[@]}"

# --keep-directory-symlink: a package that still carries /lib or /bin must land behind the folder's links to /usr
inside bash --norc -euc '
  for deb in /download/debs/*.deb; do
    dpkg-deb --fsys-tarfile "$deb" | tar -x -C / --no-same-owner --keep-directory-symlink
  done
  # normally the install scripts link these two libraries (update-alternatives)
  printf "%s\n" /usr/lib/x86_64-linux-gnu/openblas-pthread /usr/lib/x86_64-linux-gnu/blas > /etc/ld.so.conf.d/hv-quest.conf
  mkdir -p /logs /work /game /settings
  ldconfig'
echo "ready: $(du -sh "$root" | cut -f1) in $root"
