#!/bin/sh
# Kraplia for Linux: checks the dependencies, then opens the setup wizard
# (language → install folder → theme → city → autostart).
set -e
cd "$(dirname "$0")"

if python3 -c 'import gi; gi.require_version("Gtk", "3.0"); from gi.repository import Gtk; import cairo' 2>/dev/null; then
    exec python3 ./kraplia.py --setup
fi

echo "Kraplia needs Python 3 with GTK 3 bindings (PyGObject) and pycairo."
echo
if command -v apt >/dev/null 2>&1; then
    echo "  sudo apt install python3-gi python3-gi-cairo gir1.2-gtk-3.0"
    echo "  optional: sudo apt install gir1.2-keybinder-3.0 gir1.2-ayatanaappindicator3-0.1"
elif command -v dnf >/dev/null 2>&1; then
    echo "  sudo dnf install python3-gobject python3-cairo gtk3"
    echo "  optional: sudo dnf install keybinder3 libayatana-appindicator-gtk3"
elif command -v pacman >/dev/null 2>&1; then
    echo "  sudo pacman -S python-gobject python-cairo gtk3"
    echo "  optional: sudo pacman -S libkeybinder3 libayatana-appindicator"
elif command -v zypper >/dev/null 2>&1; then
    echo "  sudo zypper install python3-gobject python3-gobject-cairo python3-cairo typelib-1_0-Gtk-3_0"
else
    echo "  Install PyGObject, pycairo and GTK 3 with your package manager."
fi
echo
echo "Then run this script again:  sh install.sh"
exit 1
