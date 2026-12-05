#!/bin/sh
# Kraplia for Linux: checks the dependencies, then opens the setup wizard
# (language → install folder → theme → city → autostart).
set -e
cd "$(dirname "$0")"

# Package names for the optional extras, per package manager.
if command -v apt >/dev/null 2>&1; then
    BASE="sudo apt install python3-gi python3-gi-cairo gir1.2-gtk-3.0"
    WAYLAND="sudo apt install gir1.2-gtklayershell-0.1 wl-clipboard"
    EXTRA="sudo apt install gir1.2-ayatanaappindicator3-0.1 gir1.2-keybinder-3.0"
elif command -v dnf >/dev/null 2>&1; then
    BASE="sudo dnf install python3-gobject python3-cairo gtk3"
    WAYLAND="sudo dnf install gtk-layer-shell wl-clipboard"
    EXTRA="sudo dnf install libayatana-appindicator-gtk3 keybinder3"
elif command -v pacman >/dev/null 2>&1; then
    BASE="sudo pacman -S python-gobject python-cairo gtk3"
    WAYLAND="sudo pacman -S gtk-layer-shell wl-clipboard"
    EXTRA="sudo pacman -S libayatana-appindicator libkeybinder3"
elif command -v zypper >/dev/null 2>&1; then
    BASE="sudo zypper install python3-gobject python3-gobject-cairo python3-cairo typelib-1_0-Gtk-3_0"
    WAYLAND="sudo zypper install typelib-1_0-GtkLayerShell-0_1 wl-clipboard"
    EXTRA=""
else
    BASE=""
    WAYLAND=""
    EXTRA=""
fi

if python3 -c 'import gi; gi.require_version("Gtk", "3.0"); from gi.repository import Gtk; import cairo' 2>/dev/null; then
    # On Wayland, suggest the packages that let the island run natively.
    if [ -n "$WAYLAND_DISPLAY" ] || [ "$XDG_SESSION_TYPE" = "wayland" ]; then
        if ! python3 -c 'import gi; gi.require_version("GtkLayerShell", "0.1"); from gi.repository import GtkLayerShell' 2>/dev/null \
           || ! command -v wl-paste >/dev/null 2>&1; then
            echo "Tip: you are on Wayland. For a native island and clipboard history, install:"
            if [ -n "$WAYLAND" ]; then echo "  $WAYLAND"; else echo "  gtk-layer-shell and wl-clipboard"; fi
            echo "Without them Kraplia runs through XWayland."
            echo
        fi
    fi
    exec python3 ./kraplia.py --setup
fi

echo "Kraplia needs Python 3 with GTK 3 bindings (PyGObject) and pycairo."
echo
if [ -n "$BASE" ]; then
    echo "  $BASE"
    echo "  for Wayland: $WAYLAND"
    if [ -n "$EXTRA" ]; then echo "  optional (tray icon, hotkeys on X11): $EXTRA"; fi
else
    echo "  Install PyGObject, pycairo and GTK 3 with your package manager."
    echo "  On Wayland, also install gtk-layer-shell and wl-clipboard."
fi
echo
echo "Then run this script again:  sh install.sh"
exit 1
