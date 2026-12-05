#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Kraplia (Крапля) for Linux — a "Dynamic Island" at the top of the screen.

Python 3 + GTK 3 + cairo. Runs natively on Wayland desktops with the layer-shell protocol
(KDE Plasma, Hyprland, Sway, river, Wayfire, COSMIC…), on GNOME through XWayland, and on X11.
Music via MPRIS, weather via open-meteo.com, lyrics via lrclib.net.

    python3 kraplia.py            run (first launch shows the setup wizard)
    python3 kraplia.py --setup    show the setup wizard again
    python3 kraplia.py --lang fr  run once in another language

Commands for the running island (bind them to keys in your desktop's settings):
    python3 kraplia.py --toggle       open or close the panel
    python3 kraplia.py --hide         hide or show the island
    python3 kraplia.py --next-theme   next theme
    python3 kraplia.py --quit         quit Kraplia
"""
import os
import sys



def _pick_backend():
    """Where the island runs:
    * X11 session: an ordinary X11 window;
    * Wayland with layer-shell (KDE Plasma, Hyprland, Sway, river, Wayfire, COSMIC…): natively, as a
      layer surface like panels and docks (needs the gtk-layer-shell package);
    * Wayland without layer-shell (GNOME) or without gtk-layer-shell: through XWayland.
    KRAPLIA_BACKEND=x11 or KRAPLIA_BACKEND=wayland forces the choice."""
    if os.environ.get("GDK_BACKEND"):
        return
    want = os.environ.get("KRAPLIA_BACKEND", "").lower()
    if want == "x11" or not os.environ.get("WAYLAND_DISPLAY"):
        if want == "x11" or os.environ.get("DISPLAY"):
            os.environ["GDK_BACKEND"] = "x11"
        return
    desktop = (os.environ.get("XDG_CURRENT_DESKTOP", "") + ":" + os.environ.get("XDG_SESSION_DESKTOP", "")).lower()
    if want != "wayland" and "gnome" in desktop:  # Mutter has no layer-shell
        os.environ["GDK_BACKEND"] = "x11"
        return
    import gi as _gi
    try:
        _gi.require_version("GtkLayerShell", "0.1")
    except ValueError:  # gtk-layer-shell is not installed
        os.environ["GDK_BACKEND"] = "x11"


_pick_backend()

import json
import math
import re
import shutil
import subprocess
import threading
import time
import urllib.parse
import urllib.request

import gi

gi.require_version("Gtk", "3.0")
gi.require_version("Gdk", "3.0")
gi.require_version("Pango", "1.0")
gi.require_version("PangoCairo", "1.0")
gi.require_version("GdkPixbuf", "2.0")
from gi.repository import Gdk, GdkPixbuf, Gio, GLib, Gtk, Pango, PangoCairo  # noqa: E402
import cairo  # noqa: E402

GtkLayerShell = None  # native Wayland: the island is a layer surface (package gtk-layer-shell)
if os.environ.get("GDK_BACKEND") != "x11" and os.environ.get("WAYLAND_DISPLAY"):
    try:
        gi.require_version("GtkLayerShell", "0.1")
        from gi.repository import GtkLayerShell
    except (ValueError, ImportError):
        GtkLayerShell = None


def on_wayland():
    """True when GTK talks to a Wayland compositor directly (not through XWayland)."""
    d = Gdk.Display.get_default()
    return d is not None and not (d.get_name() or "").startswith(":")


def layer_mode():
    """True when the island runs as a native Wayland layer surface."""
    if GtkLayerShell is None or not on_wayland():
        return False
    try:
        return bool(GtkLayerShell.is_supported())
    except AttributeError:  # gtk-layer-shell older than 0.6
        return True


try:  # optional: global hotkeys on X11 (package gir1.2-keybinder-3.0)
    gi.require_version("Keybinder", "3.0")
    from gi.repository import Keybinder
except (ValueError, ImportError):
    Keybinder = None

AppInd = None  # optional: tray icon (gir1.2-ayatanaappindicator3-0.1)
for _name in ("AyatanaAppIndicator3", "AppIndicator3"):
    try:
        gi.require_version(_name, "0.1")
        AppInd = getattr(__import__("gi.repository", fromlist=[_name]), _name)
        break
    except (ValueError, ImportError, AttributeError):
        pass

VERSION = "1.4.1"
APP_ID = "io.github.hs89isn.Kraplia"
HERE = os.path.dirname(os.path.abspath(__file__))
CONFIG_DIR = os.path.join(os.environ.get("XDG_CONFIG_HOME") or os.path.expanduser("~/.config"), "kraplia")
DATA_HOME = os.environ.get("XDG_DATA_HOME") or os.path.expanduser("~/.local/share")
UA = "Kraplia/" + VERSION + " (Linux desktop widget)"
FONT = "Inter, Cantarell, Ubuntu, Noto Sans, DejaVu Sans, Sans"


# ─────────────────────────────── languages ───────────────────────────────

class L:
    codes = ["uk", "en", "ru", "fr", "de", "es", "pl"]
    names = ["Українська", "English", "Русский", "Français", "Deutsch", "Español", "Polski"]
    cur = 0
    table = {}

    DAYS = {
        "uk": ["понеділок", "вівторок", "середа", "четвер", "пʼятниця", "субота", "неділя"],
        "en": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"],
        "ru": ["понедельник", "вторник", "среда", "четверг", "пятница", "суббота", "воскресенье"],
        "fr": ["lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi", "dimanche"],
        "de": ["Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag", "Sonntag"],
        "es": ["lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo"],
        "pl": ["poniedziałek", "wtorek", "środa", "czwartek", "piątek", "sobota", "niedziela"],
    }
    MONTHS = {
        "uk": ["січня", "лютого", "березня", "квітня", "травня", "червня", "липня", "серпня",
               "вересня", "жовтня", "листопада", "грудня"],
        "en": ["January", "February", "March", "April", "May", "June", "July", "August",
               "September", "October", "November", "December"],
        "ru": ["января", "февраля", "марта", "апреля", "мая", "июня", "июля", "августа",
               "сентября", "октября", "ноября", "декабря"],
        "fr": ["janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août",
               "septembre", "octobre", "novembre", "décembre"],
        "de": ["Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August",
               "September", "Oktober", "November", "Dezember"],
        "es": ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto",
               "septiembre", "octubre", "noviembre", "diciembre"],
        "pl": ["stycznia", "lutego", "marca", "kwietnia", "maja", "czerwca", "lipca", "sierpnia",
               "września", "października", "listopada", "grudnia"],
    }

    @classmethod
    def load(cls):
        try:
            with open(os.path.join(HERE, "lang.json"), encoding="utf-8") as f:
                cls.table = json.load(f)
        except (OSError, ValueError):
            cls.table = {}

    @classmethod
    def set(cls, code):
        cls.cur = cls.codes.index(code) if code in cls.codes else 1

    @classmethod
    def code(cls):
        return cls.codes[cls.cur]

    @classmethod
    def t(cls, uk):
        if cls.cur == 0:
            return uk
        row = cls.table.get(uk)
        return row[cls.cur - 1] if row else uk

    @staticmethod
    def system_code():
        for var in ("LANGUAGE", "LC_ALL", "LC_MESSAGES", "LANG"):
            v = os.environ.get(var, "")
            if v and v not in ("C", "POSIX"):
                c = v.split(":")[0][:2].lower()
                return c if c in L.codes else "en"
        return "en"

    @classmethod
    def mmhg(cls):
        return cls.code() in ("uk", "ru")

    @classmethod
    def num(cls, x, fmt="%.1f"):
        s = fmt % x
        if s.endswith(".0"):
            s = s[:-2]
        return s if cls.code() == "en" else s.replace(".", ",")

    @classmethod
    def day_name(cls, weekday):
        return cls.DAYS[cls.code()][weekday]

    @classmethod
    def date_line(cls, t):
        c = cls.code()
        day, d, month = cls.DAYS[c][t.tm_wday], t.tm_mday, cls.MONTHS[c][t.tm_mon - 1]
        if c == "en":
            s = "%s, %s %d" % (day, month, d)
        elif c == "fr":
            s = "%s %d %s" % (day, d, month)
        elif c == "de":
            s = "%s, %d. %s" % (day, d, month)
        elif c == "es":
            s = "%s, %d de %s" % (day, d, month)
        else:
            s = "%s, %d %s" % (day, d, month)
        return cap(s)


def cap(s):
    return s[:1].upper() + s[1:]


# ─────────────────────────────── themes & settings ───────────────────────────────

def hexc(h):
    h = h.lstrip("#")
    return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0)


class Theme:
    def __init__(self, name, bg1, bg2, accent, glow=None, light=False):
        self.name, self.light = name, light
        self.bg1, self.bg2, self.accent = hexc(bg1), hexc(bg2), hexc(accent)
        self.glow = hexc(glow) if glow else None
        self.fg = hexc("#111114") if light else (1, 1, 1)
        self.sub = (0.43, 0.43, 0.45, 1) if light else (1, 1, 1, 0.59)
        self.card = (0, 0, 0, 0.055) if light else (1, 1, 1, 0.086)


THEMES = [
    Theme("Класика", "#000000", "#000000", "#0A84FF"),
    Theme("Графіт", "#1C1C1E", "#2C2C2E", "#FF9F0A"),
    Theme("Неон", "#0D0221", "#1B0B3A", "#00F5D4", "#9B5DE5"),
    Theme("Океан", "#001A33", "#00416A", "#4CC9F0"),
    Theme("Захід", "#2B0F2E", "#6A1B3A", "#FF7A59", "#FF7A59"),
    Theme("Ліс", "#0B1F14", "#17402A", "#6EE7A8"),
    Theme("Сакура", "#2A1120", "#47203A", "#FF8FB1"),
    Theme("Скло", "#1E1E24", "#2A2A33", "#BF5AF2"),
    Theme("Світла", "#F5F5F7", "#FFFFFF", "#007AFF", None, True),
]
GLASS = 7

DEFAULT_CITIES = {"uk": ("Київ", 50.4501, 30.5234), "en": ("London", 51.5085, -0.1257),
                  "ru": ("Київ", 50.4501, 30.5234), "fr": ("Paris", 48.8534, 2.3488),
                  "de": ("Berlin", 52.5244, 13.4105), "es": ("Madrid", 40.4165, -3.7026),
                  "pl": ("Warszawa", 52.2298, 21.0118)}


class Settings:
    DEFAULTS = {
        "lang": "", "theme": 0, "size": 1, "notch": False, "seconds": False, "eyes": True,
        "lyrics": True, "lyrics_in_pill": True, "hide_fullscreen": True, "click_to_open": False,
        "weather_in_pill": True, "city": "Київ", "lat": 50.4501, "lon": 30.5234,
    }

    def __init__(self):
        self.__dict__.update(self.DEFAULTS)
        try:
            with open(os.path.join(CONFIG_DIR, "settings.json"), encoding="utf-8") as f:
                data = json.load(f)
            for k, v in data.items():
                if k in self.DEFAULTS and type(v) is type(self.DEFAULTS[k]):
                    setattr(self, k, v)
                elif k in ("lat", "lon") and isinstance(v, int):
                    setattr(self, k, float(v))
        except (OSError, ValueError):
            pass
        self.theme = max(0, min(len(THEMES) - 1, self.theme))
        self.size = max(0, min(2, self.size))

    def save(self):
        try:
            os.makedirs(CONFIG_DIR, exist_ok=True)
            data = {k: getattr(self, k) for k in self.DEFAULTS}
            tmp = os.path.join(CONFIG_DIR, "settings.json.tmp")
            with open(tmp, "w", encoding="utf-8") as f:
                json.dump(data, f, ensure_ascii=False, indent=1)
            os.replace(tmp, os.path.join(CONFIG_DIR, "settings.json"))
        except OSError:
            pass

    @property
    def scale(self):
        return (0.88, 1.0, 1.15)[self.size]


AUTOSTART_FILE = os.path.join(os.environ.get("XDG_CONFIG_HOME") or os.path.expanduser("~/.config"),
                              "autostart", "kraplia.desktop")
MENU_FILE = os.path.join(DATA_HOME, "applications", "kraplia.desktop")


def desktop_entry(script_dir):
    py = os.path.join(script_dir, "kraplia.py")
    return ("[Desktop Entry]\nType=Application\nName=Kraplia\nName[uk]=Крапля\nName[ru]=Крапля\n"
            "Comment=" + L.t("Крапля — острів для Linux") + "\n"
            "Exec=python3 \"" + py + "\"\nIcon=" + os.path.join(script_dir, "kraplia.png") + "\n"
            "Terminal=false\nCategories=Utility;\nStartupNotify=false\nX-GNOME-Autostart-enabled=true\n")


def autostart_enabled():
    return os.path.exists(AUTOSTART_FILE)


def set_autostart(on, script_dir=HERE):
    try:
        if on:
            os.makedirs(os.path.dirname(AUTOSTART_FILE), exist_ok=True)
            with open(AUTOSTART_FILE, "w", encoding="utf-8") as f:
                f.write(desktop_entry(script_dir))
        elif os.path.exists(AUTOSTART_FILE):
            os.remove(AUTOSTART_FILE)
    except OSError:
        pass


# ─────────────────────────────── services ───────────────────────────────

def http_json(url, timeout=10):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return json.loads(r.read().decode("utf-8"))


def in_background(work, done):
    """Runs work() on a thread and calls done(result, error) back on the GTK thread."""
    def run():
        try:
            res, err = work(), None
        except Exception as e:  # network errors, bad JSON …
            res, err = None, e
        GLib.idle_add(lambda: (done(res, err), False)[1])
    threading.Thread(target=run, daemon=True).start()


def geocode(name):
    url = ("https://geocoding-api.open-meteo.com/v1/search?count=1&language=" + L.code() +
           "&name=" + urllib.parse.quote(name))
    res = (http_json(url, 8).get("results") or [None])[0]
    if not res:
        return None
    return res.get("name", name), float(res["latitude"]), float(res["longitude"])


def fetch_weather(lat, lon):
    url = ("https://api.open-meteo.com/v1/forecast?latitude=%.4f&longitude=%.4f" % (lat, lon) +
           "&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,"
           "wind_speed_10m,wind_direction_10m,surface_pressure,is_day"
           "&hourly=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,"
           "temperature_2m_min,sunrise,sunset&timezone=auto&forecast_days=4&wind_speed_unit=ms")
    j = http_json(url)
    c = j["current"]
    w = {"temp": c["temperature_2m"], "feels": c["apparent_temperature"], "hum": c["relative_humidity_2m"],
         "code": int(c["weather_code"]), "wind": c["wind_speed_10m"], "dir": c["wind_direction_10m"],
         "hpa": c["surface_pressure"], "day": bool(c.get("is_day", 1)), "hours": [], "days": [],
         "sunrise": "", "sunset": ""}
    now = c["time"][:13]
    h = j.get("hourly", {})
    times = h.get("time", [])
    start = next((i for i, t in enumerate(times) if t[:13] >= now), 0)
    for i in range(start, min(len(times), start + 6)):
        w["hours"].append({"time": None if i == start else times[i][11:16], "temp": h["temperature_2m"][i],
                           "code": int(h["weather_code"][i]), "day": bool(h["is_day"][i])})
    d = j.get("daily", {})
    for i, t in enumerate(d.get("time", [])):
        wd = time.strptime(t, "%Y-%m-%d").tm_wday
        w["days"].append({"i": i, "wday": wd, "code": int(d["weather_code"][i]),
                          "max": d["temperature_2m_max"][i], "min": d["temperature_2m_min"][i]})
    if d.get("sunrise"):
        w["sunrise"], w["sunset"] = d["sunrise"][0][11:16], d["sunset"][0][11:16]
    return w


def describe(c):
    if c == 0: return L.t("Ясно")
    if c == 1: return L.t("Переважно ясно")
    if c == 2: return L.t("Мінлива хмарність")
    if c == 3: return L.t("Хмарно")
    if c in (45, 48): return L.t("Туман")
    if 51 <= c <= 57: return L.t("Мряка")
    if 61 <= c <= 65: return L.t("Дощ")
    if c in (66, 67): return L.t("Крижаний дощ")
    if 71 <= c <= 77: return L.t("Сніг")
    if 80 <= c <= 82: return L.t("Злива")
    if c in (85, 86): return L.t("Снігопад")
    if c >= 95: return L.t("Гроза")
    return "—"


def wind_name(deg):
    keys = ["Пн", "ПнСх", "Сх", "ПдСх", "Пд", "ПдЗх", "Зх", "ПнЗх"]
    return L.t(keys[int(round(deg / 45.0)) % 8])


def deg(t):
    return "%d°" % int(round(t))


def fetch_lyrics(title, artist, length):
    q = urllib.parse.urlencode({"track_name": title, "artist_name": artist})
    results = http_json("https://lrclib.net/api/search?" + q, 10)
    best = None
    for r in results:
        if not r.get("syncedLyrics"):
            continue
        if best is None or (length and abs((r.get("duration") or 0) - length) < 3):
            best = r
            if length and abs((r.get("duration") or 0) - length) < 3:
                break
    if not best:
        return []
    lines = []
    for raw in best["syncedLyrics"].splitlines():
        m = re.match(r"\[(\d+):(\d+(?:\.\d+)?)\](.*)", raw)
        if m:
            lines.append((int(m.group(1)) * 60 + float(m.group(2)), m.group(3).strip()))
    return lines


PLAYER_NAMES = {"spotify": "Spotify", "firefox": "Firefox", "chromium": "Chromium", "chrome": "Chrome",
                "vlc": "VLC", "rhythmbox": "Rhythmbox", "mpv": "mpv", "elisa": "Elisa",
                "audacious": "Audacious", "clementine": "Clementine", "strawberry": "Strawberry",
                "brave": "Brave", "lollypop": "Lollypop", "amberol": "Amberol", "cider": "Cider"}


class Media:
    """Reads the active MPRIS player over D-Bus."""

    def __init__(self):
        self.bus = None
        try:
            self.bus = Gio.bus_get_sync(Gio.BusType.SESSION, None)
        except GLib.Error:
            pass
        self.name = None
        self.info = None  # dict: title, artist, art, length, status, pos, pos_at, player

    def _call(self, dest, path, iface, method, args, ret):
        return self.bus.call_sync(dest, path, iface, method, args,
                                  GLib.VariantType(ret) if ret else None,
                                  Gio.DBusCallFlags.NONE, 500, None).unpack()

    def poll(self):
        if not self.bus:
            return
        try:
            names = [n for n in self._call("org.freedesktop.DBus", "/org/freedesktop/DBus",
                                           "org.freedesktop.DBus", "ListNames", None, "(as)")[0]
                     if n.startswith("org.mpris.MediaPlayer2.")]
        except GLib.Error:
            names = []
        best, best_rank = None, 0
        for n in names:
            try:
                props = self._call(n, "/org/mpris/MediaPlayer2", "org.freedesktop.DBus.Properties", "GetAll",
                                   GLib.Variant("(s)", ("org.mpris.MediaPlayer2.Player",)), "(a{sv})")[0]
            except GLib.Error:
                continue
            status = props.get("PlaybackStatus", "Stopped")
            meta = props.get("Metadata") or {}
            rank = {"Playing": 3, "Paused": 2}.get(status, 0)
            if n == self.name and rank:
                rank += 0.5  # prefer the player we already show
            if rank > best_rank and meta.get("xesam:title"):
                best, best_rank = (n, status, meta, props.get("Position", 0)), rank
        if not best:
            self.name, self.info = None, None
            return
        n, status, meta, pos = best
        artist = meta.get("xesam:artist") or []
        if isinstance(artist, str):
            artist = [artist]
        short = n[len("org.mpris.MediaPlayer2."):].split(".")[0].lower()
        self.name = n
        self.info = {"title": meta.get("xesam:title") or L.t("Без назви"), "artist": ", ".join(artist),
                     "art": meta.get("mpris:artUrl") or "", "length": (meta.get("mpris:length") or 0) / 1e6,
                     "status": status, "pos": (pos or 0) / 1e6, "pos_at": time.monotonic(),
                     "player": PLAYER_NAMES.get(short, short.capitalize())}

    def position(self):
        i = self.info
        if not i:
            return 0
        p = i["pos"] + (time.monotonic() - i["pos_at"] if i["status"] == "Playing" else 0)
        return min(p, i["length"]) if i["length"] else p

    def command(self, method):
        if self.bus and self.name:
            self.bus.call(self.name, "/org/mpris/MediaPlayer2", "org.mpris.MediaPlayer2.Player", method,
                          None, None, Gio.DBusCallFlags.NONE, 1000, None, None, None)


class Volume:
    def __init__(self):
        self.tool = "wpctl" if shutil.which("wpctl") else "pactl" if shutil.which("pactl") else None

    def get(self):
        try:
            if self.tool == "wpctl":
                out = subprocess.run(["wpctl", "get-volume", "@DEFAULT_AUDIO_SINK@"], capture_output=True,
                                     text=True, timeout=2).stdout
                m = re.search(r"([\d.]+)", out)
                return (int(round(float(m.group(1)) * 100)) if m else 0), "MUTED" in out
            if self.tool == "pactl":
                out = subprocess.run(["pactl", "get-sink-volume", "@DEFAULT_SINK@"], capture_output=True,
                                     text=True, timeout=2).stdout
                m = re.search(r"(\d+)%", out)
                mute = subprocess.run(["pactl", "get-sink-mute", "@DEFAULT_SINK@"], capture_output=True,
                                      text=True, timeout=2).stdout
                return (int(m.group(1)) if m else 0), "yes" in mute
        except (OSError, subprocess.SubprocessError):
            pass
        return None, False

    def set(self, pct):
        pct = max(0, min(100, int(pct)))
        try:
            if self.tool == "wpctl":
                subprocess.Popen(["wpctl", "set-volume", "@DEFAULT_AUDIO_SINK@", "%.2f" % (pct / 100.0)])
                subprocess.Popen(["wpctl", "set-mute", "@DEFAULT_AUDIO_SINK@", "0"])
            elif self.tool == "pactl":
                subprocess.Popen(["pactl", "set-sink-volume", "@DEFAULT_SINK@", "%d%%" % pct])
                subprocess.Popen(["pactl", "set-sink-mute", "@DEFAULT_SINK@", "0"])
        except OSError:
            pass

    def toggle_mute(self):
        try:
            if self.tool == "wpctl":
                subprocess.Popen(["wpctl", "set-mute", "@DEFAULT_AUDIO_SINK@", "toggle"])
            elif self.tool == "pactl":
                subprocess.Popen(["pactl", "set-sink-mute", "@DEFAULT_SINK@", "toggle"])
        except OSError:
            pass


def read_file(path, default=""):
    try:
        with open(path, encoding="utf-8") as f:
            return f.read()
    except OSError:
        return default


class SysInfo:
    def __init__(self):
        self.prev_cpu = None
        self.prev_net = None
        self.cpu = 0.0
        self.down = self.up = 0.0

    def sample(self):
        parts = read_file("/proc/stat").split("\n", 1)[0].split()[1:]
        if parts:
            vals = [int(x) for x in parts]
            idle, total = vals[3] + (vals[4] if len(vals) > 4 else 0), sum(vals)
            if self.prev_cpu:
                dt, di = total - self.prev_cpu[1], idle - self.prev_cpu[0]
                self.cpu = 100.0 * (dt - di) / dt if dt > 0 else 0
            self.prev_cpu = (idle, total)
        rx = tx = 0
        for line in read_file("/proc/net/dev").splitlines()[2:]:
            name, _, rest = line.partition(":")
            if name.strip() == "lo":
                continue
            f = rest.split()
            if len(f) >= 9:
                rx += int(f[0])
                tx += int(f[8])
        now = time.monotonic()
        if self.prev_net:
            dt = max(0.001, now - self.prev_net[2])
            self.down, self.up = (rx - self.prev_net[0]) / dt, (tx - self.prev_net[1]) / dt
        self.prev_net = (rx, tx, now)

    @staticmethod
    def memory():
        info = {}
        for line in read_file("/proc/meminfo").splitlines():
            k, _, v = line.partition(":")
            info[k] = int(v.split()[0]) if v.split() else 0
        total = info.get("MemTotal", 1) / 1048576.0
        avail = info.get("MemAvailable", 0) / 1048576.0
        return total - avail, total

    @staticmethod
    def disk():
        try:
            st = os.statvfs(os.path.expanduser("~"))
            return st.f_bavail * st.f_frsize / 1e9, st.f_blocks * st.f_frsize / 1e9
        except OSError:
            return 0, 0

    @staticmethod
    def battery():
        base = "/sys/class/power_supply"
        try:
            for n in sorted(os.listdir(base)):
                if n.startswith("BAT"):
                    cap_ = read_file(os.path.join(base, n, "capacity")).strip()
                    st = read_file(os.path.join(base, n, "status")).strip()
                    if cap_:
                        return int(cap_), st in ("Charging", "Full", "Not charging")
        except OSError:
            pass
        return None, True

    @staticmethod
    def uptime():
        try:
            return float(read_file("/proc/uptime").split()[0])
        except (IndexError, ValueError):
            return 0

    @staticmethod
    def own_mb():
        m = re.search(r"VmRSS:\s+(\d+)", read_file("/proc/self/status"))
        return int(m.group(1)) / 1024.0 if m else 0


def speed(bps):
    if bps >= 1048576:
        return L.num(bps / 1048576.0) + L.t(" МБ/с")
    return "%d" % (bps / 1024) + L.t(" КБ/с")


QUICK = [
    ("folder", "Файли", [["xdg-open", os.path.expanduser("~")]]),
    ("term", "Термінал", [["x-terminal-emulator"], ["gnome-terminal"], ["kgx"], ["konsole"], ["xfce4-terminal"],
                          ["kitty"], ["alacritty"], ["tilix"], ["xterm"]]),
    ("calc", "Калькулятор", [["gnome-calculator"], ["kcalc"], ["qalculate-gtk"], ["galculator"],
                             ["mate-calc"], ["xcalc"]]),
    ("shot", "Знімок екрана", [["gnome-screenshot", "-i"], ["spectacle"], ["flameshot", "gui"],
                               ["xfce4-screenshooter"], ["ksnip"]]),
    ("gear", "Налаштування", [["gnome-control-center"], ["systemsettings"], ["xfce4-settings-manager"],
                              ["cinnamon-settings"], ["mate-control-center"]]),
    ("lock", "Заблокувати", [["loginctl", "lock-session"], ["xdg-screensaver", "lock"]]),
]


def launch_first(cmds):
    for c in cmds:
        if shutil.which(c[0]):
            try:
                subprocess.Popen(c, start_new_session=True, stdin=subprocess.DEVNULL,
                                 stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                return True
            except OSError:
                pass
    return False


# ─────────────────────────────── drawing helpers ───────────────────────────────

def clamp01(x):
    return 0.0 if x < 0 else 1.0 if x > 1 else x


def lerp(a, b, t):
    return a + (b - a) * t


def rgba(cr, c, a=1.0):
    if len(c) == 4:
        cr.set_source_rgba(c[0], c[1], c[2], c[3] * a)
    else:
        cr.set_source_rgba(c[0], c[1], c[2], a)


def rrect(cr, x, y, w, h, r, top=True):
    r = max(0, min(r, w / 2.0, h / 2.0))
    rt = r if top else 0
    cr.new_sub_path()
    cr.move_to(x + rt, y)
    cr.line_to(x + w - rt, y)
    if rt:
        cr.arc(x + w - rt, y + rt, rt, -math.pi / 2, 0)
    cr.line_to(x + w, y + h - r)
    cr.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    cr.line_to(x + r, y + h)
    cr.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    cr.line_to(x, y + rt)
    if rt:
        cr.arc(x + rt, y + rt, rt, math.pi, 1.5 * math.pi)
    cr.close_path()


def fill(cr, c, x, y, w, h, r, a=1.0):
    rgba(cr, c, a)
    rrect(cr, x, y, w, h, r)
    cr.fill()


_fonts = {}


def font(size, bold=False):
    key = (size, bold)
    fd = _fonts.get(key)
    if fd is None:
        fd = Pango.FontDescription.from_string(FONT)
        fd.set_absolute_size(size * Pango.SCALE)
        fd.set_weight(Pango.Weight.SEMIBOLD if bold else Pango.Weight.NORMAL)
        _fonts[key] = fd
    return fd


def layout(cr, s, size, bold=False):
    lay = PangoCairo.create_layout(cr)
    lay.set_font_description(font(size, bold))
    lay.set_text(s, -1)
    return lay


def measure(cr, s, size, bold=False):
    return layout(cr, s, size, bold).get_pixel_size()[0]


def text(cr, s, size, color, x, y, w, h, align=0, bold=False, wrap=False, a=1.0):
    """align: 0 left, 1 center, 2 right. Vertically centered in (y, h)."""
    if not s:
        return
    lay = layout(cr, s, size, bold)
    lay.set_width(int(max(1, w) * Pango.SCALE))
    lay.set_alignment((Pango.Alignment.LEFT, Pango.Alignment.CENTER, Pango.Alignment.RIGHT)[align])
    if wrap:
        lay.set_wrap(Pango.WrapMode.WORD_CHAR)
        lay.set_height(int(h * Pango.SCALE))
        lay.set_ellipsize(Pango.EllipsizeMode.END)
    else:
        lay.set_ellipsize(Pango.EllipsizeMode.END)
    tw, th = lay.get_pixel_size()
    rgba(cr, color, a)
    cr.move_to(x, y + (h - th) / 2.0)
    PangoCairo.show_layout(cr, lay)


def icon(cr, name, cx, cy, s, color, a=1.0):
    """Small line icons drawn with cairo, centered at (cx, cy), size s."""
    cr.save()
    rgba(cr, color, a)
    cr.set_line_width(max(1.3, s * 0.1))
    cr.set_line_cap(cairo.LINE_CAP_ROUND)
    cr.set_line_join(cairo.LINE_JOIN_ROUND)
    h = s / 2.0
    if name == "home":
        cr.move_to(cx - h, cy - h * 0.05); cr.line_to(cx, cy - h * 0.9); cr.line_to(cx + h, cy - h * 0.05)
        cr.move_to(cx - h * 0.7, cy - h * 0.3); cr.line_to(cx - h * 0.7, cy + h * 0.85)
        cr.line_to(cx + h * 0.7, cy + h * 0.85); cr.line_to(cx + h * 0.7, cy - h * 0.3); cr.stroke()
    elif name == "clip":
        rrect(cr, cx - h * 0.75, cy - h * 0.7, h * 1.5, h * 1.65, h * 0.2); cr.stroke()
        rrect(cr, cx - h * 0.35, cy - h * 0.95, h * 0.7, h * 0.45, h * 0.12); cr.fill()
    elif name == "note":
        rrect(cr, cx - h * 0.8, cy - h * 0.9, h * 1.6, h * 1.8, h * 0.25); cr.stroke()
        for i in range(3):
            yy = cy - h * 0.4 + i * h * 0.4
            cr.move_to(cx - h * 0.45, yy); cr.line_to(cx + h * (0.45 if i < 2 else 0.1), yy)
        cr.stroke()
    elif name == "timer":
        cr.arc(cx, cy + h * 0.1, h * 0.8, 0, 2 * math.pi); cr.stroke()
        cr.move_to(cx, cy + h * 0.1); cr.line_to(cx, cy - h * 0.35)
        cr.move_to(cx - h * 0.25, cy - h * 0.95); cr.line_to(cx + h * 0.25, cy - h * 0.95); cr.stroke()
    elif name == "system":
        for i, hh in enumerate((0.6, 1.1, 1.6)):
            xx = cx - h * 0.7 + i * h * 0.7
            cr.move_to(xx, cy + h * 0.8); cr.line_to(xx, cy + h * 0.8 - hh * h)
        cr.stroke()
    elif name == "look":
        cr.arc(cx, cy, h * 0.9, 0, 2 * math.pi); cr.stroke()
        cr.arc(cx, cy, h * 0.9, -math.pi / 2, math.pi / 2); cr.close_path(); cr.fill()
    elif name == "pin":
        cr.arc(cx, cy - h * 0.3, h * 0.45, 0, 2 * math.pi); cr.fill()
        cr.move_to(cx, cy + h * 0.1); cr.line_to(cx, cy + h * 0.95); cr.stroke()
    elif name == "pinoff":
        cr.arc(cx, cy - h * 0.3, h * 0.42, 0, 2 * math.pi)
        cr.move_to(cx, cy + h * 0.12); cr.line_to(cx, cy + h * 0.95); cr.stroke()
    elif name == "play":
        cr.move_to(cx - h * 0.55, cy - h * 0.8); cr.line_to(cx + h * 0.8, cy); cr.line_to(cx - h * 0.55, cy + h * 0.8)
        cr.close_path(); cr.fill()
    elif name == "pause":
        rrect(cr, cx - h * 0.65, cy - h * 0.8, h * 0.45, h * 1.6, h * 0.12); cr.fill()
        rrect(cr, cx + h * 0.2, cy - h * 0.8, h * 0.45, h * 1.6, h * 0.12); cr.fill()
    elif name in ("next", "prev"):
        d = 1 if name == "next" else -1
        for k in (-0.45, 0.4):
            bx = cx + d * k * h
            cr.move_to(bx - d * h * 0.45, cy - h * 0.6); cr.line_to(bx + d * h * 0.45, cy)
            cr.line_to(bx - d * h * 0.45, cy + h * 0.6); cr.close_path()
        cr.fill()
    elif name in ("vol", "mute"):
        cr.move_to(cx - h * 0.9, cy - h * 0.3); cr.line_to(cx - h * 0.5, cy - h * 0.3)
        cr.line_to(cx - h * 0.05, cy - h * 0.75); cr.line_to(cx - h * 0.05, cy + h * 0.75)
        cr.line_to(cx - h * 0.5, cy + h * 0.3); cr.line_to(cx - h * 0.9, cy + h * 0.3); cr.close_path(); cr.fill()
        if name == "vol":
            cr.arc(cx - h * 0.05, cy, h * 0.5, -0.8, 0.8); cr.stroke()
            cr.arc(cx - h * 0.05, cy, h * 0.9, -0.8, 0.8); cr.stroke()
        else:
            cr.move_to(cx + h * 0.3, cy - h * 0.35); cr.line_to(cx + h * 0.95, cy + h * 0.35)
            cr.move_to(cx + h * 0.95, cy - h * 0.35); cr.line_to(cx + h * 0.3, cy + h * 0.35); cr.stroke()
    elif name == "folder":
        cr.move_to(cx - h, cy - h * 0.6); cr.line_to(cx - h * 0.25, cy - h * 0.6); cr.line_to(cx, cy - h * 0.3)
        cr.line_to(cx + h, cy - h * 0.3); cr.line_to(cx + h, cy + h * 0.75); cr.line_to(cx - h, cy + h * 0.75)
        cr.close_path(); cr.stroke()
    elif name == "term":
        rrect(cr, cx - h, cy - h * 0.8, h * 2, h * 1.6, h * 0.25); cr.stroke()
        cr.move_to(cx - h * 0.55, cy - h * 0.3); cr.line_to(cx - h * 0.15, cy); cr.line_to(cx - h * 0.55, cy + h * 0.3)
        cr.move_to(cx + h * 0.05, cy + h * 0.35); cr.line_to(cx + h * 0.55, cy + h * 0.35); cr.stroke()
    elif name == "calc":
        rrect(cr, cx - h * 0.75, cy - h, h * 1.5, h * 2, h * 0.25); cr.stroke()
        cr.move_to(cx - h * 0.4, cy - h * 0.5); cr.line_to(cx + h * 0.4, cy - h * 0.5); cr.stroke()
        for i in range(2):
            for j in range(2):
                cr.arc(cx - h * 0.3 + i * h * 0.6, cy + h * 0.05 + j * h * 0.5, h * 0.09, 0, 2 * math.pi); cr.fill()
    elif name == "shot":
        for sx in (-1, 1):
            for sy in (-1, 1):
                cr.move_to(cx + sx * h, cy + sy * h * 0.35); cr.line_to(cx + sx * h, cy + sy * h * 0.85)
                cr.line_to(cx + sx * h * 0.5, cy + sy * h * 0.85)
        cr.stroke()
        cr.arc(cx, cy, h * 0.3, 0, 2 * math.pi); cr.fill()
    elif name == "gear":
        cr.arc(cx, cy, h * 0.55, 0, 2 * math.pi); cr.stroke()
        for i in range(8):
            ang = i * math.pi / 4
            cr.move_to(cx + math.cos(ang) * h * 0.65, cy + math.sin(ang) * h * 0.65)
            cr.line_to(cx + math.cos(ang) * h * 0.95, cy + math.sin(ang) * h * 0.95)
        cr.stroke()
    elif name == "lock":
        rrect(cr, cx - h * 0.75, cy - h * 0.15, h * 1.5, h * 1.1, h * 0.2); cr.fill()
        cr.arc(cx, cy - h * 0.25, h * 0.45, math.pi, 2 * math.pi); cr.stroke()
    elif name == "globe":
        cr.arc(cx, cy, h * 0.9, 0, 2 * math.pi); cr.stroke()
        cr.save(); cr.translate(cx, cy); cr.scale(0.45, 1); cr.arc(0, 0, h * 0.9, 0, 2 * math.pi); cr.restore()
        cr.move_to(cx - h * 0.9, cy); cr.line_to(cx + h * 0.9, cy); cr.stroke()
    elif name == "loc":
        cr.arc(cx, cy - h * 0.25, h * 0.55, math.pi * 0.85, math.pi * 2.15)
        cr.line_to(cx, cy + h * 0.95); cr.close_path(); cr.stroke()
        cr.arc(cx, cy - h * 0.25, h * 0.18, 0, 2 * math.pi); cr.fill()
    elif name == "music":
        cr.move_to(cx - h * 0.2, cy + h * 0.55); cr.line_to(cx - h * 0.2, cy - h * 0.8)
        cr.line_to(cx + h * 0.7, cy - h); cr.line_to(cx + h * 0.7, cy + h * 0.35); cr.stroke()
        cr.arc(cx - h * 0.45, cy + h * 0.6, h * 0.28, 0, 2 * math.pi); cr.fill()
        cr.arc(cx + h * 0.45, cy + h * 0.4, h * 0.28, 0, 2 * math.pi); cr.fill()
    elif name == "refresh":
        cr.arc(cx, cy, h * 0.75, 0.3, 2 * math.pi - 0.5); cr.stroke()
        cr.move_to(cx + h * 0.75, cy - h * 0.6); cr.line_to(cx + h * 0.75, cy - h * 0.05); cr.line_to(cx + h * 0.2, cy - h * 0.05)
        cr.stroke()
    cr.restore()


def draw_wx(cr, code, day, x, y, s, mono=None):
    """Weather icon in the box (x, y, s, s). mono: draw everything in one color."""
    cr.save()
    cx, cy = x + s / 2.0, y + s / 2.0
    sun = (1.0, 0.8, 0.2)
    cloud = (0.93, 0.94, 0.97)
    dark = (0.62, 0.65, 0.72)
    drop = (0.35, 0.65, 1.0)

    def col(c):
        rgba(cr, mono if mono else c)

    def sun_at(px, py, r):
        if day:
            col(sun)
            cr.arc(px, py, r, 0, 2 * math.pi); cr.fill()
            cr.set_line_width(max(1.2, s * 0.06)); cr.set_line_cap(cairo.LINE_CAP_ROUND)
            for i in range(8):
                a = i * math.pi / 4
                cr.move_to(px + math.cos(a) * r * 1.35, py + math.sin(a) * r * 1.35)
                cr.line_to(px + math.cos(a) * r * 1.75, py + math.sin(a) * r * 1.75)
            cr.stroke()
        else:
            col((0.95, 0.9, 0.7))
            cr.arc(px, py, r * 1.1, 0, 2 * math.pi)
            cr.new_sub_path(); cr.arc_negative(px + r * 0.55, py - r * 0.4, r * 0.9, 2 * math.pi, 0)
            cr.set_fill_rule(cairo.FILL_RULE_EVEN_ODD); cr.fill(); cr.set_fill_rule(cairo.FILL_RULE_WINDING)

    def cloud_at(px, py, w, c):
        col(c)
        r = w * 0.22
        cr.arc(px - w * 0.22, py + r * 0.3, r, 0, 2 * math.pi); cr.fill()
        cr.arc(px + w * 0.05, py - r * 0.35, r * 1.35, 0, 2 * math.pi); cr.fill()
        cr.arc(px + w * 0.3, py + r * 0.35, r * 0.95, 0, 2 * math.pi); cr.fill()
        rrect(cr, px - w * 0.44, py + r * 0.1, w * 0.88, r * 1.2, r * 0.6); cr.fill()

    if code == 0:
        sun_at(cx, cy, s * 0.22)
    elif code in (1, 2):
        sun_at(cx - s * 0.12, cy - s * 0.12, s * 0.17)
        cloud_at(cx + s * 0.08, cy + s * 0.1, s * 0.62, cloud)
    elif code in (45, 48):
        cr.set_line_width(s * 0.07); cr.set_line_cap(cairo.LINE_CAP_ROUND); col(dark)
        for i in range(4):
            yy = y + s * (0.3 + i * 0.14)
            cr.move_to(x + s * (0.18 + 0.06 * (i % 2)), yy); cr.line_to(x + s * (0.82 - 0.06 * (i % 2)), yy)
        cr.stroke()
    else:
        heavy = code >= 61
        cloud_at(cx, cy - s * 0.08, s * 0.8, dark if heavy or code == 3 else cloud)
        if 51 <= code <= 67 or 80 <= code <= 82:
            col(drop); cr.set_line_width(max(1.2, s * 0.06)); cr.set_line_cap(cairo.LINE_CAP_ROUND)
            for i in range(3):
                xx = cx - s * 0.18 + i * s * 0.18
                cr.move_to(xx, cy + s * 0.2); cr.line_to(xx - s * 0.05, cy + s * 0.36)
            cr.stroke()
        elif 71 <= code <= 77 or code in (85, 86):
            col(cloud)
            for i in range(3):
                cr.arc(cx - s * 0.18 + i * s * 0.18, cy + s * 0.28 + (i % 2) * s * 0.06, s * 0.045, 0, 2 * math.pi)
                cr.fill()
        elif code >= 95:
            col(sun)
            cr.move_to(cx + s * 0.02, cy + s * 0.12); cr.line_to(cx - s * 0.1, cy + s * 0.3)
            cr.line_to(cx + s * 0.01, cy + s * 0.3); cr.line_to(cx - s * 0.06, cy + s * 0.46)
            cr.line_to(cx + s * 0.12, cy + s * 0.25); cr.line_to(cx + s * 0.01, cy + s * 0.25); cr.close_path()
            cr.fill()
    cr.restore()


def on_accent(t):
    r, g, b = t.accent
    return (0.07, 0.07, 0.08) if (r * 0.299 + g * 0.587 + b * 0.114) > 0.6 else (1, 1, 1)


def clock(sec):
    sec = max(0, int(sec))
    h, m, s = sec // 3600, sec % 3600 // 60, sec % 60
    return "%d:%02d:%02d" % (h, m, s) if h else "%02d:%02d" % (m, s)


# ─────────────────────────────── the island ───────────────────────────────

PAD, PILL_H, EXP_W, EXP_H, TOP = 14, 34, 500, 310, 8
TAB_NAMES = ["Головна", "Погода", "Буфер обміну", "Нотатки", "Таймер", "Система", "Вигляд"]
TAB_ICONS = ["home", None, "clip", "note", "timer", "system", "look"]
NOTES_FILE = os.path.join(CONFIG_DIR, "notes.txt")


class Island(Gtk.ApplicationWindow):
    def __init__(self, app, settings):
        Gtk.ApplicationWindow.__init__(self, application=app, title="Kraplia")
        self.app, self.S = app, settings
        self.set_decorated(False)
        self.set_resizable(False)
        self.set_skip_taskbar_hint(True)
        self.set_skip_pager_hint(True)
        self.set_keep_above(True)
        self.set_type_hint(Gdk.WindowTypeHint.UTILITY)
        self.set_focus_on_map(False)
        self.set_app_paintable(True)
        self.stick()
        self.get_style_context().add_class("kraplia")
        vis = self.get_screen().get_rgba_visual()
        if vis is not None:
            self.set_visual(vis)
        # Wayland: a layer surface anchored to the top edge, like panels and docks
        self.layer = layer_mode()
        self.layer_now = None
        self.kb_on = False
        self.pointer_in = False
        self.wl_paste = None
        self.wl_first = True
        if self.layer:
            GtkLayerShell.init_for_window(self)
            try:
                GtkLayerShell.set_namespace(self, "kraplia")
            except AttributeError:
                pass
            GtkLayerShell.set_anchor(self, GtkLayerShell.Edge.TOP, True)
            GtkLayerShell.set_margin(self, GtkLayerShell.Edge.TOP, 0)
            GtkLayerShell.set_exclusive_zone(self, 0)
            if hasattr(GtkLayerShell, "set_keyboard_mode"):
                # the keyboard goes to the island only when you click into notes or the city field
                GtkLayerShell.set_keyboard_mode(self, GtkLayerShell.KeyboardMode.ON_DEMAND)
            else:
                GtkLayerShell.set_keyboard_interactivity(self, False)
            self.apply_layer()

        # state
        self.cw, self.ch, self.vw, self.vh = 160.0, float(PILL_H), 0.0, 0.0
        self.expanded = False
        self.pinned = False
        self.tab = 0
        self.zones = []
        self.hot = None
        self.mouse = (-1, -1)
        self.ox = self.oy = 0
        self.anim_id = 0
        self.tick_id = 0
        self.hover_id = 0
        self.inside_since = None
        self.outside_since = None
        self.blink = False
        self.act = None  # toast: (text, sub, icon, until)
        self.timer_done = False
        self.user_hidden = False
        self.fs_hidden = False
        self.region = None
        self.media = Media()
        self.track_key = None
        self.lyrics = []
        self.lyrics_status = ""
        self.art_cache = {}
        self.weather = None
        self.weather_err = None
        self.weather_at = 0
        self.weather_busy = False
        self.volume = Volume()
        self.vol, self.muted = None, False
        self.vol_drag = False
        self.sysinfo = SysInfo()
        self.clips = []  # (text, time)
        self.clip_scroll = 0
        self.self_copy = None
        self.tm_mode = 0  # 0 timer, 1 stopwatch
        self.tm_total, self.tm_left, self.tm_end, self.tm_run = 300, 300, 0, False
        self.sw_acc, self.sw_start, self.sw_run = 0.0, 0.0, False
        self.editing_city = False
        self.city_status = ""
        self.last_batt = None
        self.notes_dirty = 0

        self.fixed = Gtk.Fixed()
        self.add(self.fixed)
        self.area = Gtk.DrawingArea()
        self.area.add_events(Gdk.EventMask.BUTTON_PRESS_MASK | Gdk.EventMask.BUTTON_RELEASE_MASK |
                             Gdk.EventMask.POINTER_MOTION_MASK | Gdk.EventMask.SCROLL_MASK |
                             Gdk.EventMask.ENTER_NOTIFY_MASK | Gdk.EventMask.LEAVE_NOTIFY_MASK)
        self.area.connect("draw", self.on_draw)
        self.area.connect("button-press-event", self.on_press)
        self.area.connect("button-release-event", self.on_release)
        self.area.connect("motion-notify-event", self.on_motion)
        self.area.connect("scroll-event", self.on_scroll)
        self.area.connect("enter-notify-event", self.on_enter)
        self.area.connect("leave-notify-event", self.on_leave)
        self.fixed.put(self.area, 0, 0)

        self.notes = Gtk.TextView()
        self.notes.set_name("knotes")
        self.notes.set_wrap_mode(Gtk.WrapMode.WORD_CHAR)
        self.notes.get_buffer().set_text(read_file(NOTES_FILE))
        self.notes.get_buffer().connect("changed", self.on_notes_changed)
        self.notes_scroll = Gtk.ScrolledWindow()
        self.notes_scroll.set_name("knotes-scroll")
        self.notes_scroll.set_policy(Gtk.PolicyType.NEVER, Gtk.PolicyType.AUTOMATIC)
        self.notes_scroll.add(self.notes)
        self.fixed.put(self.notes_scroll, 0, 0)

        self.city = Gtk.Entry()
        self.city.set_name("kcity")
        self.city.set_has_frame(False)
        self.city.connect("activate", self.on_city_enter)
        self.fixed.put(self.city, 0, 0)

        self.css = Gtk.CssProvider()
        Gtk.StyleContext.add_provider_for_screen(Gdk.Screen.get_default(), self.css,
                                                 Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
        self.connect("key-press-event", self.on_key)
        self.connect("realize", lambda *a: self.update_region())
        self.connect("delete-event", lambda *a: True)

        clip = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
        clip.connect("owner-change", self.on_clipboard)
        if self.layer:
            # on Wayland only the focused app hears about clipboard changes; wl-paste can watch them for us
            self.start_wl_clipboard()
        try:
            km = Gdk.Keymap.get_for_display(Gdk.Display.get_default())
            self.caps = km.get_caps_lock_state()
            km.connect("state-changed", self.on_keymap)
        except (AttributeError, TypeError):
            self.caps = None

        self.apply_size()
        self.apply_css()
        self.show_all()
        self.notes_scroll.hide()
        self.city.hide()
        self.update_region()
        self.tick()
        GLib.timeout_add_seconds(2, self.slow_tick)
        self.schedule_blink()

    # ── geometry ──
    def apply_size(self):
        s = self.S.scale
        self.LW, self.LH = EXP_W + PAD * 2, EXP_H + TOP + PAD
        w, h = int(math.ceil(self.LW * s)), int(math.ceil(self.LH * s))
        self.area.set_size_request(w, h)
        self.set_size_request(w, h)
        self.resize(w, h)
        disp = Gdk.Display.get_default()
        mon = disp.get_primary_monitor() or disp.get_monitor(0)
        g = mon.get_geometry()
        if not self.layer:  # on Wayland the compositor centres the layer surface for us
            self.move(g.x + (g.width - w) // 2, g.y)
        self.region = None
        self.update_region()

    def island_rect(self):
        y = 0 if self.S.notch else TOP
        return (self.LW - self.cw) / 2.0, y, self.cw, self.ch

    def update_region(self):
        if not self.get_realized():
            return
        s = self.S.scale
        x, y, w, h = self.island_rect()
        r = (int(x * s) - 1, int(y * s) - 1, int(math.ceil(w * s)) + 2, int(math.ceil(h * s)) + 2)
        if r != self.region:
            self.region = r
            self.input_shape_combine_region(cairo.Region(cairo.RectangleInt(*r)))

    def target_size(self):
        if self.expanded:
            return EXP_W, EXP_H
        return self.pill_width(), PILL_H

    def animate(self):
        if not self.anim_id:
            self.anim_id = GLib.timeout_add(16, self.anim_step)

    def anim_step(self):
        tw, th = self.target_size()
        k, c, dt = 320.0, 30.0, 1 / 60.0
        self.vw += (k * (tw - self.cw) - c * self.vw) * dt
        self.vh += (k * (th - self.ch) - c * self.vh) * dt
        self.cw += self.vw * dt
        self.ch += self.vh * dt
        done = abs(tw - self.cw) < 0.3 and abs(th - self.ch) < 0.3 and abs(self.vw) < 2 and abs(self.vh) < 2
        if done:
            self.cw, self.ch, self.vw, self.vh = float(tw), float(th), 0.0, 0.0
        self.update_region()
        self.area.queue_draw()
        if done:
            self.anim_id = 0
            self.update_widgets()
            return False
        return True

    def set_expanded(self, on):
        if on == self.expanded:
            return
        self.expanded = on
        if not on:
            self.editing_city = False
            self.save_notes()
            self.set_focus(None)
        else:
            self.refresh_volume()
            self.maybe_weather()
        self.update_widgets()
        self.animate()

    def set_tab(self, i):
        self.tab = i
        self.editing_city = False
        if i == 5:
            self.sysinfo.sample()
        if i == 1:
            self.maybe_weather(force=self.weather is None)
        self.update_widgets()
        self.area.queue_draw()

    def update_widgets(self):
        s = self.S.scale
        x0, y0, _, _ = self.island_rect()
        ready = self.expanded and not self.anim_id
        if ready and self.tab == 3:
            self.fixed.move(self.notes_scroll, int((x0 + 22) * s), int((y0 + 58) * s))
            self.notes_scroll.set_size_request(int(456 * s), int(200 * s))
            self.notes_scroll.show_all()
        else:
            self.notes_scroll.hide()
        if ready and self.tab == 6 and self.editing_city:
            self.fixed.move(self.city, int((x0 + 41) * s), int((y0 + 271) * s))
            self.city.set_size_request(int(138 * s), int(24 * s))
            self.city.show()
            self.want_keyboard(True)
            self.present()
            self.city.grab_focus()
        else:
            self.city.hide()
        self.want_keyboard(ready and (self.tab == 3 or (self.tab == 6 and self.editing_city)))

    # ── Wayland helpers ──
    def apply_layer(self):
        """Top layer: fullscreen windows cover the island. Overlay: it stays above them."""
        if not self.layer:
            return
        want = GtkLayerShell.Layer.TOP if self.S.hide_fullscreen else GtkLayerShell.Layer.OVERLAY
        if want != self.layer_now:
            self.layer_now = want
            GtkLayerShell.set_layer(self, want)

    def want_keyboard(self, on):
        """Old gtk-layer-shell (< 0.6) has no on-demand keyboard: take it only while a text field is open."""
        if not self.layer or hasattr(GtkLayerShell, "set_keyboard_mode") or on == self.kb_on:
            return
        self.kb_on = on
        GtkLayerShell.set_keyboard_interactivity(self, on)

    def on_enter(self, *a):
        self.pointer_in = True
        self.start_hover_poll()

    def on_leave(self, w, e):
        # crossing into our own text field is not leaving the island
        if e.detail != Gdk.NotifyType.INFERIOR:
            self.pointer_in = False

    def start_wl_clipboard(self):
        exe = shutil.which("wl-paste")
        if not exe:
            return False
        try:
            p = subprocess.Popen([exe, "--no-newline", "--type", "text", "--watch", "sh", "-c", "cat; printf '\\0'"],
                                 stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
        except OSError:
            return False
        self.wl_paste = p

        def reader():
            buf = b""
            while True:
                chunk = p.stdout.read1(65536) if hasattr(p.stdout, "read1") else p.stdout.read(1)
                if not chunk:
                    break
                buf += chunk
                while b"\0" in buf:
                    item, buf = buf.split(b"\0", 1)
                    GLib.idle_add(self.on_wl_clip, item.decode("utf-8", "replace"))
        threading.Thread(target=reader, daemon=True).start()
        return True

    def on_wl_clip(self, txt):
        if self.wl_first:  # wl-paste reports what is already in the clipboard right away
            self.wl_first = False
            return False
        self.add_clip(txt)
        return False

    def stop(self):
        if self.wl_paste is not None:
            try:
                self.wl_paste.terminate()
            except OSError:
                pass
            self.wl_paste = None

    def apply_css(self):
        t = THEMES[self.S.theme]
        fg = "rgb(%d,%d,%d)" % tuple(int(v * 255) for v in t.fg)
        ac = "rgb(%d,%d,%d)" % tuple(int(v * 255) for v in t.accent)
        size = int(14 * self.S.scale)
        css = ("window.kraplia, window.kraplia > fixed { background-color: transparent; }\n"
               "#knotes-scroll, #knotes-scroll viewport, #knotes, #knotes text { background-color: transparent;"
               " background-image: none; border: none; color: %s; caret-color: %s; font-size: %dpx; }\n"
               "#kcity { background: transparent; border: none; box-shadow: none; color: %s; caret-color: %s;"
               " font-size: %dpx; min-height: 0; padding: 0 2px; }\n" % (fg, ac, size, fg, ac, int(12.5 * self.S.scale)))
        self.css.load_from_data(css.encode("utf-8"))

    # ── timers ──
    def tick(self):
        self.tick_id = 0
        try:
            self.media.poll()
        except Exception:
            pass
        self.on_media_update()
        if self.tm_run and self.tm_mode == 0 and self.timer_left() <= 0:
            self.finish_timer()
        if self.expanded and self.tab == 5:
            self.sysinfo.sample()
        if self.act and time.monotonic() > self.act[3]:
            self.act = None
        if not self.anim_id:
            tw, _ = self.target_size()
            if abs(tw - self.cw) > 0.5:
                self.animate()
        self.area.queue_draw()
        playing = self.media.info and self.media.info["status"] == "Playing"
        if self.S.seconds or self.tm_run or self.sw_run:
            interval = 250 if playing else 500
        else:
            interval = 250 if playing else 1000
        self.tick_id = GLib.timeout_add(interval, self.tick)
        return False

    def slow_tick(self):
        self.maybe_weather()
        self.check_fullscreen()
        cap_, charging = SysInfo.battery()
        if cap_ is not None:
            if self.last_batt is not None and charging != self.last_batt[1]:
                self.toast(L.t("Заряджання") if charging else L.t("Від батареї"), "%d%%" % cap_, "system")
            elif self.last_batt is not None and not charging and cap_ <= 15 < self.last_batt[0]:
                self.toast(L.t("Низький заряд"), "%d%%" % cap_, "system")
            self.last_batt = (cap_, charging)
        if self.notes_dirty and time.monotonic() - self.notes_dirty > 1.5:
            self.save_notes()
        return True

    def schedule_blink(self):
        def close():
            if self.S.eyes and not self.expanded:
                self.blink = True
                self.area.queue_draw()
                GLib.timeout_add(140, opened)
            else:
                self.schedule_blink()
            return False

        def opened():
            self.blink = False
            self.area.queue_draw()
            self.schedule_blink()
            return False
        GLib.timeout_add(int(3200 + 2400 * ((time.time() * 7.3) % 1)), close)

    def check_fullscreen(self):
        if self.layer:  # Wayland: the layer we sit on decides (see apply_layer)
            self.apply_layer()
            return
        hide = False
        if self.S.hide_fullscreen:
            try:
                aw = Gdk.Screen.get_default().get_active_window()
                own = self.get_window()
                if aw is not None and aw != own:
                    hide = bool(aw.get_state() & Gdk.WindowState.FULLSCREEN)
            except (AttributeError, TypeError):
                hide = False
        if hide != self.fs_hidden:
            self.fs_hidden = hide
            self.update_visibility()

    def update_visibility(self):
        if self.user_hidden or self.fs_hidden:
            self.hide()
        else:
            self.show()
            self.set_keep_above(True)

    # ── hover ──
    def start_hover_poll(self):
        if not self.hover_id:
            self.hover_id = GLib.timeout_add(60, self.hover_poll)

    def pointer_inside(self):
        win = self.get_window()
        if win is None:
            return False
        if self.layer and not self.pointer_in:
            # Wayland tells us where the pointer is only while it is over the island
            return False
        seat = Gdk.Display.get_default().get_default_seat()
        _, px, py, _ = win.get_device_position(seat.get_pointer())
        s = self.S.scale
        x, y, w, h = self.island_rect()
        return x * s - 2 <= px <= (x + w) * s + 2 and y * s - 2 <= py <= (y + h) * s + 2

    def hover_poll(self):
        now = time.monotonic()
        inside = self.pointer_inside()
        if inside:
            self.outside_since = None
            if self.inside_since is None:
                self.inside_since = now
            if (not self.expanded and not self.S.click_to_open and not self.timer_done
                    and now - self.inside_since > 0.18):
                self.set_expanded(True)
            return True
        self.inside_since = None
        if self.hot is not None:
            self.hot = None
            self.area.queue_draw()
        if not self.expanded:
            self.hover_id = 0
            return False
        if self.outside_since is None:
            self.outside_since = now
        busy = self.pinned or self.editing_city or self.vol_drag or (self.tab == 3 and self.notes.has_focus())
        if not busy and now - self.outside_since > 0.45:
            self.set_expanded(False)
            self.hover_id = 0
            return False
        return True

    # ── events ──
    def zone(self, x, y, w, h, zid, cb, right=None):
        self.zones.append((self.ox + x, self.oy + y, w, h, zid, cb, right))

    def hit(self, ex, ey):
        s = self.S.scale
        lx, ly = ex / s, ey / s
        for z in reversed(self.zones):
            if z[0] <= lx <= z[0] + z[2] and z[1] <= ly <= z[1] + z[3]:
                return z
        return None

    def is_hot(self, zid):
        return self.hot == zid

    def on_motion(self, w, e):
        self.mouse = (e.x, e.y)
        z = self.hit(e.x, e.y)
        zid = z[4] if z else None
        if self.vol_drag:
            self.drag_volume(e.x)
        if zid != self.hot:
            self.hot = zid
            self.area.queue_draw()
        self.start_hover_poll()
        return True

    def on_press(self, w, e):
        if e.type != Gdk.EventType.BUTTON_PRESS:
            return True
        if e.button == 3:
            z = self.hit(e.x, e.y)
            if z and z[6]:
                z[6]()
                self.area.queue_draw()
            else:
                self.app.popup_menu(e)
            return True
        if e.button != 1:
            return True
        if self.timer_done:
            self.timer_done = False
            self.animate()
            self.area.queue_draw()
            return True
        if not self.expanded:
            self.set_expanded(True)
            return True
        z = self.hit(e.x, e.y)
        if z:
            if z[4] != "city" and self.editing_city:
                self.editing_city = False
                self.update_widgets()
            z[5]()
            if self.vol_drag:
                self.drag_volume(e.x)
        self.area.queue_draw()
        return True

    def on_release(self, w, e):
        if self.vol_drag:
            self.vol_drag = False
            self.drag_volume(e.x, commit=True)
        return True

    def on_scroll(self, w, e):
        d = 0
        if e.direction == Gdk.ScrollDirection.UP:
            d = -1
        elif e.direction == Gdk.ScrollDirection.DOWN:
            d = 1
        elif e.direction == Gdk.ScrollDirection.SMOOTH:
            d = 1 if e.delta_y > 0 else -1 if e.delta_y < 0 else 0
        if not d or not self.expanded:
            return True
        if self.tab == 2:
            self.clip_scroll = max(0, min(max(0, len(self.clips) - 5), self.clip_scroll + d))
        elif self.tab == 0 and self.vol is not None:
            self.vol = max(0, min(100, self.vol - d * 5))
            self.volume.set(self.vol)
        elif self.tab == 4 and self.tm_mode == 0 and not self.tm_run:
            self.add_minutes(-d)
        self.area.queue_draw()
        return True

    def on_key(self, w, e):
        if e.keyval == Gdk.KEY_Escape:
            if self.editing_city:
                self.editing_city = False
                self.update_widgets()
            else:
                self.set_expanded(False)
            return True
        return False

    # ── features ──
    def toast(self, msg, sub="", ic="", secs=2.6):
        self.act = (msg, sub, ic, time.monotonic() + secs)
        self.animate()
        self.area.queue_draw()

    def on_keymap(self, km):
        st = km.get_caps_lock_state()
        if self.caps is not None and st != self.caps:
            self.toast(L.t("Caps Lock увімкнено") if st else L.t("Caps Lock вимкнено"), "", "lock", 1.6)
        self.caps = st

    def on_clipboard(self, clip, ev):
        if self.wl_paste is not None:  # wl-paste already watches the clipboard
            return
        clip.request_text(lambda c, txt: self.add_clip(txt))

    def add_clip(self, txt):
        if not txt or not txt.strip():
            return
        if txt == self.self_copy:
            self.self_copy = None
            return
        again = any(t == txt for t, _ in self.clips)
        self.clips = [(t, ts) for t, ts in self.clips if t != txt]
        self.clips.insert(0, (txt, time.time()))
        del self.clips[30:]
        one = " ".join(txt.split())
        self.toast(L.t("Скопійовано знову") if again else L.t("Скопійовано"), one[:60], "clip")

    def copy(self, txt):
        self.self_copy = txt
        wl_copy = shutil.which("wl-copy") if self.layer else None
        if wl_copy:
            try:
                subprocess.run([wl_copy], input=txt.encode("utf-8"), timeout=3, check=False)
            except (OSError, subprocess.SubprocessError):
                Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD).set_text(txt, -1)
        else:
            Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD).set_text(txt, -1)
        self.toast(L.t("Скопійовано"), " ".join(txt.split())[:60], "clip")

    def on_notes_changed(self, buf):
        self.notes_dirty = time.monotonic()

    def save_notes(self):
        if not self.notes_dirty:
            return
        self.notes_dirty = 0
        buf = self.notes.get_buffer()
        txt = buf.get_text(buf.get_start_iter(), buf.get_end_iter(), True)
        try:
            os.makedirs(CONFIG_DIR, exist_ok=True)
            with open(NOTES_FILE, "w", encoding="utf-8") as f:
                f.write(txt)
        except OSError:
            pass

    def on_city_enter(self, entry):
        name = entry.get_text().strip()
        if not name:
            return
        self.city_status = L.t("Шукаю…")
        self.area.queue_draw()

        def done(res, err):
            if res:
                self.S.city, self.S.lat, self.S.lon = res
                self.S.save()
                self.city_status = ""
                self.editing_city = False
                self.weather, self.weather_at = None, 0
                self.maybe_weather(force=True)
            else:
                self.city_status = L.t("Місто не знайдено") if not err else L.t("Немає з'єднання")
            self.update_widgets()
            self.area.queue_draw()
        in_background(lambda: geocode(name), done)

    def maybe_weather(self, force=False):
        if self.weather_busy:
            return
        age = time.time() - self.weather_at
        if not force and age < (900 if self.weather_err is None else 120):
            return
        self.weather_busy = True
        lat, lon = self.S.lat, self.S.lon

        def done(res, err):
            self.weather_busy = False
            self.weather_at = time.time()
            if res:
                self.weather, self.weather_err = res, None
            else:
                self.weather_err = L.t("Немає з'єднання")
            self.animate()
            self.area.queue_draw()
        in_background(lambda: fetch_weather(lat, lon), done)

    def on_media_update(self):
        i = self.media.info
        key = (i["title"], i["artist"]) if i else None
        if key == self.track_key:
            return
        self.track_key = key
        self.lyrics, self.lyrics_status = [], ""
        if not i:
            return
        if i["status"] == "Playing":
            self.toast(i["title"], i["artist"], "music", 3)
        self.load_art(i["art"])
        if self.S.lyrics and i["artist"]:
            self.lyrics_status = L.t("Шукаю текст…")
            title, artist, length = i["title"], i["artist"], i["length"]

            def done(res, err):
                if self.track_key == (title, artist):
                    self.lyrics = res or []
                    self.lyrics_status = ""
                    self.area.queue_draw()
            in_background(lambda: fetch_lyrics(title, artist, length), done)

    def load_art(self, url):
        if not url or url in self.art_cache:
            return
        self.art_cache[url] = None
        if len(self.art_cache) > 12:
            for k in list(self.art_cache)[:6]:
                self.art_cache.pop(k, None)

        def work():
            if url.startswith("file://"):
                with open(urllib.parse.unquote(url[7:]), "rb") as f:
                    return f.read()
            req = urllib.request.Request(url, headers={"User-Agent": UA})
            with urllib.request.urlopen(req, timeout=10) as r:
                return r.read(4 * 1024 * 1024)

        def done(data, err):
            if not data:
                return
            try:
                loader = GdkPixbuf.PixbufLoader()
                loader.write(data)
                loader.close()
                pb = loader.get_pixbuf()
                side = min(pb.get_width(), pb.get_height())
                pb = pb.new_subpixbuf((pb.get_width() - side) // 2, (pb.get_height() - side) // 2, side, side)
                self.art_cache[url] = pb.scale_simple(144, 144, GdkPixbuf.InterpType.BILINEAR)
                self.area.queue_draw()
            except GLib.Error:
                pass
        in_background(work, done)

    def current_lyric(self):
        if not self.lyrics:
            return None, None
        pos = self.media.position() + 0.3
        idx = -1
        for k, (t, _) in enumerate(self.lyrics):
            if t <= pos:
                idx = k
            else:
                break
        cur = self.lyrics[idx][1] if idx >= 0 else None
        nxt = self.lyrics[idx + 1][1] if idx + 1 < len(self.lyrics) else None
        return cur, nxt

    def refresh_volume(self):
        if self.volume.tool:
            in_background(self.volume.get, lambda res, err: self._got_volume(res))

    def _got_volume(self, res):
        if res and res[0] is not None:
            self.vol, self.muted = res
            self.area.queue_draw()

    def drag_volume(self, ex, commit=False):
        s = self.S.scale
        lx = ex / s - self.ox
        self.vol = int(round(clamp01((lx - 44) / 380.0) * 100))
        self.muted = False
        if commit:
            self.volume.set(self.vol)
        self.area.queue_draw()

    def timer_left(self):
        if self.tm_run:
            return max(0.0, self.tm_end - time.monotonic())
        return self.tm_left

    def sw_elapsed(self):
        return self.sw_acc + (time.monotonic() - self.sw_start if self.sw_run else 0)

    def add_minutes(self, m):
        if self.tm_run:
            self.tm_end += m * 60
        else:
            self.tm_left = max(0, self.tm_left + m * 60)
            self.tm_total = max(60, self.tm_left)

    def finish_timer(self):
        self.tm_run = False
        self.tm_left = self.tm_total
        self.timer_done = True
        self.animate()
        launch_first([["notify-send", "-a", "Kraplia", "-i", os.path.join(HERE, "kraplia.png"),
                       L.t("Час вийшов!"), ""]])
        launch_first([["canberra-gtk-play", "-i", "alarm-clock-elapsed"],
                      ["paplay", "/usr/share/sounds/freedesktop/stereo/complete.oga"]])

    def start_stop(self):
        if self.tm_mode == 0:
            if self.tm_run:
                self.tm_left, self.tm_run = self.timer_left(), False
            elif self.tm_left > 0:
                self.tm_end, self.tm_run = time.monotonic() + self.tm_left, True
        else:
            if self.sw_run:
                self.sw_acc, self.sw_run = self.sw_elapsed(), False
            else:
                self.sw_start, self.sw_run = time.monotonic(), True
        self.animate()

    def reset_timer(self):
        if self.tm_mode == 0:
            self.tm_run, self.tm_left = False, self.tm_total
        else:
            self.sw_run, self.sw_acc = False, 0.0
        self.animate()

    def set_theme(self, i, announce=True):
        self.S.theme = i % len(THEMES)
        self.S.save()
        self.apply_css()
        if announce:
            self.toast(L.t("Тема: ") + L.t(THEMES[self.S.theme].name), "", "look", 1.6)
        self.area.queue_draw()
        self.app.rebuild_menu()

    def set_language(self, i):
        self.S.lang = L.codes[i]
        self.S.save()
        L.set(self.S.lang)
        self.weather_at = 0
        self.maybe_weather(force=True)
        self.app.rebuild_menu()
        self.area.queue_draw()

    def toggle(self, attr):
        setattr(self.S, attr, not getattr(self.S, attr))
        self.S.save()
        if attr == "notch":
            self.region = None
            self.update_region()
            self.update_widgets()
        if attr == "lyrics":
            self.track_key = None
        self.animate()

    # ── drawing ──
    def time_str(self):
        return time.strftime("%H:%M:%S" if self.S.seconds else "%H:%M")

    def pill_lyric(self):
        i = self.media.info
        if not (self.S.lyrics and self.S.lyrics_in_pill and i and i["status"] == "Playing"):
            return None
        cur, _ = self.current_lyric()
        return cur or None

    _mcr = None

    def pill_width(self):
        if Island._mcr is None:
            Island._mcr = cairo.Context(cairo.ImageSurface(cairo.FORMAT_ARGB32, 1, 1))
        cr = Island._mcr
        if self.timer_done:
            return 300
        if self.act:
            w = 42 + measure(cr, self.act[0], 13, True) + 18
            if self.act[1]:
                w += min(200, measure(cr, self.act[1], 11)) + 12
            return max(190, min(470, w))
        i = self.media.info
        if i and i["status"] == "Playing":
            line = self.pill_lyric()
            if line:
                return max(230, min(470, measure(cr, line, 13, True) + 96))
            return 230
        w = 16 + (32 if self.S.eyes else 0) + measure(cr, self.time_str(), 14.5, True) + 16
        if self.tm_run or self.sw_run:
            w += measure(cr, self.timer_pill_text(), 13, True) + 30
        if self.S.weather_in_pill and self.weather:
            w += measure(cr, deg(self.weather["temp"]), 13, True) + 34
        return max(150, w)

    def timer_pill_text(self):
        return clock(self.sw_elapsed()) if self.sw_run else clock(self.timer_left())

    def on_draw(self, w, cr):
        cr.set_operator(cairo.OPERATOR_SOURCE)
        cr.set_source_rgba(0, 0, 0, 0)
        cr.paint()
        cr.set_operator(cairo.OPERATOR_OVER)
        cr.scale(self.S.scale, self.S.scale)
        self.zones = []
        t = THEMES[self.S.theme]
        x0, y0, cw, ch = self.island_rect()
        self.ox, self.oy = x0, y0
        p = clamp01((ch - PILL_H) / float(EXP_H - PILL_H))
        if self.S.notch:
            r = lerp(16, 28, p)
        else:
            r = min(ch / 2.0, lerp(PILL_H / 2.0, 30, p))
        alpha = 0.8 if self.S.theme == GLASS else 1.0

        cr.save()
        cr.translate(x0, y0)
        rrect(cr, 0, 0, cw, ch, r, top=not self.S.notch)
        cr.save()
        cr.clip()
        g = cairo.LinearGradient(0, 0, 0, ch)
        g.add_color_stop_rgba(0, t.bg1[0], t.bg1[1], t.bg1[2], alpha)
        g.add_color_stop_rgba(1, t.bg2[0], t.bg2[1], t.bg2[2], alpha)
        cr.set_source(g)
        cr.paint()
        if t.glow and p > 0:
            rg = cairo.RadialGradient(cw * 0.15, 0, 0, cw * 0.15, 0, cw * 0.7)
            rg.add_color_stop_rgba(0, t.glow[0], t.glow[1], t.glow[2], 0.28 * p)
            rg.add_color_stop_rgba(1, t.glow[0], t.glow[1], t.glow[2], 0)
            cr.set_source(rg)
            cr.paint()
        if p < 0.35:
            cr.push_group()
            self.draw_pill(cr, t, cw)
            cr.pop_group_to_source()
            cr.paint_with_alpha(1 - p / 0.35)
        if p > 0.6:
            ca = clamp01((p - 0.6) / 0.4)
            cr.push_group()
            self.draw_expanded(cr, t)
            cr.pop_group_to_source()
            cr.paint_with_alpha(ca)
        cr.restore()
        if t.light or self.S.theme == GLASS:
            rrect(cr, 0.5, 0.5, cw - 1, ch - 1, r, top=not self.S.notch)
            rgba(cr, (0, 0, 0, 0.1) if t.light else (1, 1, 1, 0.12))
            cr.set_line_width(1)
            cr.stroke()
        cr.restore()
        if p <= 0.6:
            self.zones = []
        return True

    def draw_pill(self, cr, t, cw):
        H = PILL_H
        if self.timer_done:
            icon(cr, "timer", 20, H / 2, 15, t.accent)
            text(cr, L.t("Час вийшов!"), 13, t.fg, 38, 0, cw - 110, H, 0, True)
            text(cr, L.t("закрити"), 11, t.sub, cw - 82, 0, 66, H, 2)
            return
        if self.act:
            msg, sub, ic, _ = self.act
            if ic:
                icon(cr, ic, 21, H / 2, 15, t.accent)
            right = cw - 16
            if sub:
                sw = min(200, measure(cr, sub, 11)) + 4
                text(cr, sub, 11, t.sub, right - sw, 0, sw, H, 2)
                right -= sw + 10
            text(cr, msg, 13, t.fg, 38, 0, right - 38, H, 0, True)
            return
        i = self.media.info
        if i and i["status"] == "Playing":
            pb = self.art_cache.get(i["art"])
            if pb is not None:
                self.draw_art(cr, pb, 7, 6, 22, 7)
            else:
                fill(cr, t.accent, 7, 6, 22, 22, 7, 0.3)
                icon(cr, "music", 18, H / 2, 12, t.fg)
            line = self.pill_lyric()
            text(cr, line or i["title"], 13, t.fg, 38, 0, cw - 78, H, 1, True)
            self.draw_eq(cr, t, cw - 30, H / 2)
            return
        xl = 16
        if self.S.eyes:
            self.draw_eyes(cr, t, xl, H / 2)
            xl += 32
        ts = self.time_str()
        text(cr, ts, 14.5, t.fg, xl - 2, 0, measure(cr, ts, 14.5, True) + 10, H, 0, True)
        xr = cw - 14
        if self.tm_run or self.sw_run:
            s = self.timer_pill_text()
            w3 = measure(cr, s, 13, True)
            text(cr, s, 13, t.accent, xr - w3 - 6, 0, w3 + 6, H, 2, True)
            icon(cr, "timer", xr - w3 - 18, H / 2, 13, t.accent)
            xr -= w3 + 30
        wd = self.weather
        if self.S.weather_in_pill and wd:
            s = deg(wd["temp"])
            w2 = measure(cr, s, 13, True)
            text(cr, s, 13, t.fg, xr - w2 - 6, 0, w2 + 6, H, 2, True)
            draw_wx(cr, wd["code"], wd["day"], xr - w2 - 30, H / 2 - 10, 20)

    def draw_eyes(self, cr, t, x, cy):
        rgba(cr, t.accent if not t.light else t.fg)
        mx = 0
        if self.mouse[0] >= 0:
            mx = max(-1.5, min(1.5, (self.mouse[0] / self.S.scale - self.ox - x - 10) / 60.0))
        for k in range(2):
            ex = x + 3 + k * 11 + mx
            if self.blink:
                rrect(cr, ex, cy - 1, 7, 2, 1)
            else:
                rrect(cr, ex, cy - 6, 7, 12, 3.5)
            cr.fill()

    def draw_eq(self, cr, t, x, cy):
        ph = time.monotonic() * 7
        for k in range(4):
            h = 4 + 9 * abs(math.sin(ph * (0.7 + 0.23 * k) + k * 1.3))
            fill(cr, t.accent, x + k * 5, cy - h / 2, 3, h, 1.5)

    def draw_art(self, cr, pb, x, y, s, r):
        cr.save()
        rrect(cr, x, y, s, s, r)
        cr.clip()
        cr.translate(x, y)
        k = s / float(pb.get_width())
        cr.scale(k, k)
        Gdk.cairo_set_source_pixbuf(cr, pb, 0, 0)
        cr.paint()
        cr.restore()

    def chip(self, cr, t, x, y, w, h, label, zid, cb, sel=False, size=12, ic=None, r=9):
        hot = self.is_hot(zid)
        if sel:
            fill(cr, t.accent, x, y, w, h, r)
        else:
            fill(cr, t.card, x, y, w, h, r, 1.6 if hot else 1.0)
        col = on_accent(t) if sel else t.fg
        if ic:
            icon(cr, ic, x + 16, y + h / 2, 14, t.accent if not sel else col)
            text(cr, label, size, col, x + 28, y, w - 34, h, 0)
        else:
            text(cr, label, size, col, x + 4, y, w - 8, h, 1)
        self.zone(x, y, w, h, zid, cb)

    def toggle_ui(self, cr, t, x, y, w, label, on, zid, cb):
        hot = self.is_hot(zid)
        if hot:
            fill(cr, t.card, x - 6, y - 2, w + 12, 24, 8)
        text(cr, label, 12, t.fg, x, y, w - 44, 20, 0)
        tx = x + w - 36
        fill(cr, t.accent if on else (t.sub[0], t.sub[1], t.sub[2], 0.35), tx, y + 2, 34, 16, 8)
        rgba(cr, (1, 1, 1))
        cr.arc(tx + (26 if on else 8), y + 10, 6, 0, 2 * math.pi)
        cr.fill()
        self.zone(x - 6, y - 2, w + 12, 24, zid, cb)

    def card(self, cr, t, x, y, w, h, r=16):
        fill(cr, t.card, x, y, w, h, r)

    def draw_expanded(self, cr, t):
        for i in range(7):
            x, y = 14 + i * 42, 10
            sel, hot = self.tab == i, self.is_hot("tab%d" % i)
            if sel:
                fill(cr, t.accent, x, y, 36, 32, 11, 0.18 if t.light else 0.24)
            elif hot:
                fill(cr, t.card, x, y, 36, 32, 11)
            c = (t.accent if t.light else (1, 1, 1)) if sel else t.fg if hot else t.sub
            if TAB_ICONS[i]:
                icon(cr, TAB_ICONS[i], x + 18, y + 16, 16, c)
            else:
                draw_wx(cr, 2, True, x + 8, y + 6, 20, mono=c)
            self.zone(x, y, 36, 32, "tab%d" % i, lambda k=i: self.set_tab(k))
        text(cr, L.t(TAB_NAMES[self.tab]), 15, t.fg, 316, 10, 130, 32, 0, True)
        if self.pinned or self.is_hot("pin"):
            fill(cr, t.accent if self.pinned else t.card, EXP_W - 50, 10, 36, 32, 11, 0.24 if self.pinned else 1)
        icon(cr, "pin" if self.pinned else "pinoff", EXP_W - 32, 26, 15, t.accent if self.pinned else t.sub)
        self.zone(EXP_W - 50, 10, 36, 32, "pin", lambda: setattr(self, "pinned", not self.pinned))
        (self.draw_home, self.draw_weather, self.draw_clips, self.draw_notes, self.draw_timer,
         self.draw_system, self.draw_look)[self.tab](cr, t)

    def draw_home(self, cr, t):
        # media card
        self.card(cr, t, 14, 52, 300, 150)
        i = self.media.info
        if not i:
            icon(cr, "music", 164, 108, 26, t.sub)
            text(cr, L.t("Нічого не грає"), 13, t.sub, 14, 130, 300, 24, 1)
        else:
            pb = self.art_cache.get(i["art"])
            if pb is not None:
                self.draw_art(cr, pb, 26, 64, 76, 14)
            else:
                fill(cr, t.accent, 26, 64, 76, 76, 14, 0.25)
                icon(cr, "music", 64, 102, 28, t.fg)
            text(cr, i["title"], 15, t.fg, 114, 64, 190, 22, 0, True)
            text(cr, i["artist"], 12, t.sub, 114, 86, 190, 18, 0)
            text(cr, i["player"], 10.5, t.sub, 114, 104, 190, 16, 0, a=0.8)
            if i["length"] > 0:
                pos = self.media.position()
                fill(cr, t.sub, 114, 126, 188, 4, 2, 0.35)
                fill(cr, t.accent, 114, 126, max(4, 188 * clamp01(pos / i["length"])), 4, 2)
                text(cr, clock(pos), 10, t.sub, 26, 120, 76, 16, 0)
                text(cr, clock(i["length"]), 10, t.sub, 26, 120, 76, 16, 2)
            for k, (name, cmd, cx) in enumerate((("prev", "Previous", 158),
                                                 ("pause" if i["status"] == "Playing" else "play", "PlayPause", 208),
                                                 ("next", "Next", 258))):
                zid = "m%d" % k
                if self.is_hot(zid) or k == 1:
                    rgba(cr, t.accent if k == 1 else t.card, 1 if k == 1 else 1.5)
                    cr.arc(cx, 170, 17 if k == 1 else 15, 0, 2 * math.pi)
                    cr.fill()
                icon(cr, name, cx, 170, 14 if k == 1 else 12, on_accent(t) if k == 1 else t.fg)
                self.zone(cx - 17, 153, 34, 34, zid, lambda c=cmd: (self.media.command(c), GLib.timeout_add(250, self.tick_once)))
        # clock card
        self.card(cr, t, 322, 52, 164, 150)
        now = time.localtime()
        text(cr, time.strftime("%H:%M", now), 36, t.fg, 322, 60, 164, 48, 1, True)
        text(cr, L.date_line(now), 11.5, t.sub, 332, 108, 144, 34, 1, wrap=True)
        wd = self.weather
        if wd:
            draw_wx(cr, wd["code"], wd["day"], 352, 150, 32)
            text(cr, deg(wd["temp"]), 18, t.fg, 390, 150, 80, 32, 0, True)
            self.zone(322, 146, 164, 52, "wxmini", lambda: self.set_tab(1))
        # lyric line
        cur, nxt = self.current_lyric()
        if i and self.S.lyrics and (cur or self.lyrics_status):
            text(cr, cur or self.lyrics_status, 12.5, t.accent if cur else t.sub, 14, 206, 472, 20, 1, True)
            if nxt:
                text(cr, nxt, 10.5, t.sub, 14, 222, 472, 14, 1)
        # quick actions
        for k, (ic, label, cmds) in enumerate(QUICK):
            x = 14 + k * 80
            self.chip(cr, t, x, 240, 74, 32, L.t(label), "q%d" % k,
                      lambda c=cmds: (launch_first(c) or self.toast(L.t("Програму не знайдено"), "", "gear")),
                      size=10.5, ic=ic, r=10)
        # volume
        if self.vol is not None:
            icon(cr, "mute" if self.muted else "vol", 26, 290, 15, t.fg)
            self.zone(14, 280, 26, 20, "mute", lambda: (self.volume.toggle_mute(),
                                                         GLib.timeout_add(300, self.refresh_once)))
            fill(cr, t.sub, 44, 287, 380, 6, 3, 0.35)
            fill(cr, t.accent, 44, 287, max(6, 380 * self.vol / 100.0), 6, 3)
            rgba(cr, (1, 1, 1))
            cr.arc(44 + 380 * self.vol / 100.0, 290, 7, 0, 2 * math.pi)
            cr.fill()
            text(cr, L.t("вимк.") if self.muted else "%d%%" % self.vol, 11.5, t.sub, 432, 280, 54, 20, 2)

            def start_drag():
                self.vol_drag = True
            self.zone(40, 278, 390, 24, "vol", start_drag)

    def tick_once(self):
        self.media.poll()
        self.on_media_update()
        self.area.queue_draw()
        return False

    def refresh_once(self):
        self.refresh_volume()
        return False

    def draw_weather(self, cr, t):
        wd = self.weather
        if not wd:
            msg = self.weather_err or L.t("Завантажую погоду…")
            text(cr, msg, 14, t.sub, 14, 120, 472, 30, 1)
            if self.weather_err:
                self.chip(cr, t, 190, 160, 120, 30, L.t("Оновити"), "wxr", lambda: self.maybe_weather(True))
            return
        text(cr, self.S.city, 15, t.fg, 22, 52, 170, 22, 0, True)
        text(cr, deg(wd["temp"]), 46, t.fg, 20, 72, 170, 56, 0, True)
        text(cr, describe(wd["code"]), 13, t.fg, 22, 128, 170, 18, 0)
        text(cr, L.t("Відчувається як ") + deg(wd["feels"]), 11.5, t.sub, 22, 146, 170, 18, 0)
        draw_wx(cr, wd["code"], wd["day"], 186, 64, 84)
        hum = wd["hum"]
        hum_note = L.t("сухо") if hum < 30 else L.t("волого") if hum > 70 else L.t("комфортно")
        pres = wd["hpa"] * 0.750062 if L.mmhg() else wd["hpa"]
        rows = [(L.t("Вітер"), L.num(wd["wind"]) + L.t(" м/с") + " " + wind_name(wd["dir"])),
                (L.t("Вологість"), "%d%%  ·  %s" % (hum, hum_note)),
                (L.t("Тиск"), "%d %s" % (round(pres), L.t("мм рт. ст."))),
                (L.t("Схід сонця"), wd["sunrise"] + "  ·  " + L.t("захід ") + wd["sunset"])]
        for k, (a, b) in enumerate(rows):
            y = 52 + k * 31
            text(cr, a, 10.5, t.sub, 296, y, 190, 14, 0)
            text(cr, b, 12.5, t.fg, 296, y + 13, 190, 17, 0, True)
        self.card(cr, t, 14, 176, 472, 60, 14)
        for k, h in enumerate(wd["hours"][:6]):
            x = 14 + k * 78.6
            text(cr, h["time"] or L.t("Зараз"), 10.5, t.sub, x, 180, 78, 14, 1)
            draw_wx(cr, h["code"], h["day"], x + 28, 195, 22)
            text(cr, deg(h["temp"]), 12, t.fg, x, 216, 78, 16, 1, True)
        for k, d in enumerate(wd["days"][:4]):
            x = 14 + k * 120
            self.card(cr, t, x, 244, 112, 56, 14)
            name = L.t("Сьогодні") if d["i"] == 0 else L.t("Завтра") if d["i"] == 1 else cap(L.day_name(d["wday"]))
            text(cr, name, 11, t.sub, x + 8, 248, 96, 16, 0)
            draw_wx(cr, d["code"], True, x + 8, 266, 26)
            text(cr, deg(d["max"]) + " / " + deg(d["min"]), 12, t.fg, x + 38, 266, 70, 26, 0, True)
        self.zone(14, 52, 160, 22, "city", lambda: (self.set_tab(6), self.begin_city()))

    def draw_clips(self, cr, t):
        if not self.clips:
            icon(cr, "clip", 250, 130, 28, t.sub)
            text(cr, L.t("Порожньо"), 15, t.fg, 14, 152, 472, 22, 1, True)
            text(cr, L.t("Скопіюйте текст — він з'явиться тут"), 12, t.sub, 14, 174, 472, 20, 1)
            return
        now = time.time()
        for row, k in enumerate(range(self.clip_scroll, min(len(self.clips), self.clip_scroll + 5))):
            txt, ts = self.clips[k]
            y = 52 + row * 42
            zid = "c%d" % k
            fill(cr, t.card, 14, y, 472, 38, 11, 1.7 if self.is_hot(zid) else 1)
            text(cr, " ".join(txt.split()), 12.5, t.fg, 26, y, 370, 38, 0)
            age = now - ts
            ago = L.t("щойно") if age < 60 else ("%d" % (age // 60) + L.t(" хв")) if age < 3600 \
                else ("%d" % (age // 3600) + L.t(" год"))
            text(cr, L.t("копіювати") if self.is_hot(zid) else ago, 10.5, t.accent if self.is_hot(zid) else t.sub,
                 400, y, 76, 38, 2)

            def remove(idx=k):
                del self.clips[idx]
                self.clip_scroll = max(0, min(self.clip_scroll, len(self.clips) - 5))
            self.zone(14, y, 472, 38, zid, lambda s=txt: self.copy(s), remove)
        text(cr, L.t("Записів: ") + str(len(self.clips)) + "    ·    " +
             L.t("Клік — скопіювати знову · правий клік — видалити"), 10.5, t.sub, 18, 266, 360, 30, 0, wrap=True)
        self.chip(cr, t, 396, 268, 90, 28, L.t("Очистити"), "cclear",
                  lambda: (self.clips.clear(), setattr(self, "clip_scroll", 0)))

    def draw_notes(self, cr, t):
        self.card(cr, t, 14, 52, 472, 212, 16)
        buf = self.notes.get_buffer()
        if buf.get_char_count() == 0 and not self.notes.has_focus():
            text(cr, L.t("Напишіть тут що завгодно…"), 14, t.sub, 26, 58, 440, 22, 0)
        text(cr, L.t("Зберігаються автоматично"), 11, t.sub, 18, 270, 300, 28, 0)

        def copy_all():
            txt = buf.get_text(buf.get_start_iter(), buf.get_end_iter(), True)
            if txt.strip():
                self.copy(txt)
        self.chip(cr, t, 386, 270, 100, 28, L.t("Копіювати"), "ncopy", copy_all)

    def draw_timer(self, cr, t):
        self.chip(cr, t, 20, 54, 120, 28, L.t("Таймер"), "tm0", lambda: setattr(self, "tm_mode", 0),
                  sel=self.tm_mode == 0)
        self.chip(cr, t, 146, 54, 120, 28, L.t("Секундомір"), "tm1", lambda: setattr(self, "tm_mode", 1),
                  sel=self.tm_mode == 1)
        if self.tm_mode == 0:
            left = self.timer_left()
            run = self.tm_run
            text(cr, clock(left), 54, t.accent if run else t.fg, 20, 90, 300, 70, 0, True)
            state = L.t("до кінця") if run else L.t("на паузі") if left < self.tm_total else L.t("таймер")
            text(cr, state, 12, t.sub, 22, 158, 280, 18, 0)
            for k, m in enumerate((1, 3, 5, 10, 15, 25)):
                def preset(mm=m):
                    self.tm_run, self.tm_total, self.tm_left = False, mm * 60, mm * 60
                self.chip(cr, t, 20 + k * 50, 186, 44, 28, str(m), "tp%d" % k, preset)
            for k, (lab, m) in enumerate((("−1 хв", -1), ("+1 хв", 1), ("+5 хв", 5))):
                self.chip(cr, t, 20 + k * 100, 222, 94, 28, L.t(lab), "ta%d" % k, lambda mm=m: self.add_minutes(mm))
            running = run
        else:
            el = self.sw_elapsed()
            text(cr, clock(el) + ".%d" % (int(el * 10) % 10), 54, t.accent if self.sw_run else t.fg, 20, 90, 300, 70, 0, True)
            text(cr, L.t("секундомір") if self.sw_run else L.t("на паузі") if el > 0 else L.t("секундомір"),
                 12, t.sub, 22, 158, 280, 18, 0)
            running = self.sw_run
        self.chip(cr, t, 20, 262, 140, 32, L.t("Пауза") if running else L.t("Старт"), "tgo", self.start_stop, sel=True)
        self.chip(cr, t, 168, 262, 120, 32, L.t("Скинути"), "trs", self.reset_timer)
        hint = (L.t("Секундомір працює і тоді,") + " " + L.t("коли острів згорнуто — час видно") + " " +
                L.t("прямо в пілюлі."))
        self.card(cr, t, 330, 92, 156, 120, 14)
        icon(cr, "timer", 352, 112, 16, t.accent)
        text(cr, hint, 11, t.sub, 342, 124, 134, 84, 0, wrap=True)

    def draw_system(self, cr, t):
        si = self.sysinfo
        used, total = SysInfo.memory()
        free, dtotal = SysInfo.disk()
        bat, charging = SysInfo.battery()
        cards = [
            (L.t("Процесор"), "%d%%" % si.cpu, si.cpu / 100.0, "system"),
            (L.t("ОЗП"), L.num(used) + L.t(" з ") + L.num(total) + L.t(" ГБ"), used / max(0.1, total), "calc"),
            (L.t("Диск: ") + "~", L.num(free, "%.0f") + L.t(" ГБ вільно"), 1 - free / max(0.1, dtotal), "folder"),
        ]
        if bat is not None:
            cards.append((L.t("Батарея"), "%d%%" % bat + ("  ·  " + L.t("Заряджається") if charging else ""),
                          bat / 100.0, "lock"))
        else:
            cards.append((L.t("Живл."), L.t("мережа"), 1.0, "lock"))
        for k, (title, value, frac, ic) in enumerate(cards):
            x, y = 14 + (k % 2) * 240, 52 + (k // 2) * 96
            self.card(cr, t, x, y, 232, 88, 16)
            text(cr, title, 11.5, t.sub, x + 14, y + 8, 200, 18, 0)
            text(cr, value, 17, t.fg, x + 14, y + 28, 206, 26, 0, True)
            fill(cr, t.sub, x + 14, y + 64, 204, 6, 3, 0.3)
            fill(cr, t.accent, x + 14, y + 64, max(6, 204 * clamp01(frac)), 6, 3)
        up = SysInfo.uptime()
        upt = ("%d" % (up // 86400) + L.t(" д ") if up >= 86400 else "") + "%d" % (up % 86400 // 3600) + \
            L.t(" год ") + "%d" % (up % 3600 // 60) + L.t(" хв")
        line = ("↓ " + speed(si.down) + "   ↑ " + speed(si.up) + L.t("    ·    Працює ") + upt +
                L.t("    ·    Крапля ") + "%d" % SysInfo.own_mb() + L.t(" МБ"))
        text(cr, line, 11.5, t.sub, 14, 250, 472, 40, 1)

    def begin_city(self):
        self.editing_city = True
        self.city_status = ""
        self.city.set_text(self.S.city)
        self.update_widgets()

    def draw_look(self, cr, t):
        for k, th in enumerate(THEMES):
            cx, cy = 34 + k * 48, 70
            sel = k == self.S.theme
            if sel or self.is_hot("th%d" % k):
                rgba(cr, t.accent if sel else t.sub)
                cr.set_line_width(2)
                cr.arc(cx, cy, 17, 0, 2 * math.pi)
                cr.stroke()
            g = cairo.LinearGradient(cx - 13, cy - 13, cx + 13, cy + 13)
            g.add_color_stop_rgb(0, *th.bg2)
            g.add_color_stop_rgb(1, *th.bg1)
            cr.set_source(g)
            cr.arc(cx, cy, 13, 0, 2 * math.pi)
            cr.fill_preserve()
            rgba(cr, (0.5, 0.5, 0.5, 0.4))
            cr.set_line_width(1)
            cr.stroke()
            rgba(cr, th.accent)
            cr.arc(cx + 5, cy + 5, 5, 0, 2 * math.pi)
            cr.fill()
            self.zone(cx - 18, cy - 18, 36, 36, "th%d" % k, lambda i=k: self.set_theme(i, False))
        text(cr, L.t("Тема: ") + L.t(THEMES[self.S.theme].name), 12, t.fg, 20, 92, 220, 22, 0, True)
        text(cr, L.t("Масштаб "), 12, t.sub, 250, 92, 90, 22, 2)
        for k, lab in enumerate(("S", "M", "L")):
            def set_size(i=k):
                self.S.size = i
                self.S.save()
                self.apply_size()
                self.apply_css()
                self.update_widgets()
            self.chip(cr, t, 346 + k * 46, 90, 40, 26, lab, "sz%d" % k, set_size, sel=self.S.size == k)
        y0 = 132
        left = [("Секунди на годиннику", "seconds"), ("Персонаж «Очі»", "eyes"), ("Погода в пілюлі", "weather_in_pill"),
                ("Форма «виріз» (як MacBook)", "notch")]
        right = [("Текст пісень", "lyrics"), ("Рядок пісні в пілюлі", "lyrics_in_pill"),
                 ("Ховати в іграх і фільмах", "hide_fullscreen"), ("Відкривати кліком", "click_to_open")]
        for col, items in enumerate((left, right)):
            for k, (lab, attr) in enumerate(items):
                self.toggle_ui(cr, t, 20 + col * 238, y0 + k * 30, 222, L.t(lab), getattr(self.S, attr),
                               "t" + attr, lambda a=attr: self.toggle(a))
        # city · language · autostart
        fill(cr, t.card, 16, 270, 168, 26, 9, 1.6 if self.is_hot("city") or self.editing_city else 1)
        icon(cr, "loc", 30, 283, 13, t.accent)
        if not self.editing_city:
            text(cr, self.city_status or self.S.city, 12.5, t.fg, 41, 270, 138, 26, 0)
            self.zone(16, 270, 168, 26, "city", self.begin_city)
        elif self.city_status:
            text(cr, self.city_status, 10, t.sub, 16, 252, 168, 16, 0)
        fill(cr, t.card, 192, 270, 150, 26, 9, 1.6 if self.is_hot("lang") else 1)
        icon(cr, "globe", 206, 283, 13, t.accent)
        text(cr, L.names[L.cur], 12.5, t.fg, 218, 270, 118, 26, 0)
        self.zone(192, 270, 150, 26, "lang", lambda: self.set_language((L.cur + 1) % len(L.codes)))
        self.toggle_ui(cr, t, 356, 273, 128, L.t("Автозапуск"), autostart_enabled(), "tauto",
                       lambda: set_autostart(not autostart_enabled()))


# ─────────────────────────────── setup wizard ───────────────────────────────

WIZ_CSS = b"""
window.kwiz { background-color: #141418; color: #ffffff; }
.kwiz label { color: #ffffff; }
.kwiz .title { font-size: 22px; font-weight: 600; }
.kwiz .sub { color: rgba(255,255,255,0.6); }
.kwiz button { background-image: none; background-color: rgba(255,255,255,0.08); color: #fff;
  border: 1px solid rgba(255,255,255,0.08); border-radius: 10px; padding: 8px 14px; box-shadow: none; text-shadow: none; }
.kwiz button:hover { background-color: rgba(255,255,255,0.14); }
.kwiz button.accent { background-color: #0A84FF; border-color: #0A84FF; }
.kwiz button.sys { border-color: #0A84FF; }
.kwiz entry { background-color: rgba(255,255,255,0.08); color: #fff; border: 1px solid rgba(255,255,255,0.1);
  border-radius: 8px; box-shadow: none; }
.kwiz checkbutton label { color: #fff; }
"""


class Wizard(Gtk.ApplicationWindow):
    def __init__(self, app, settings, on_done):
        Gtk.ApplicationWindow.__init__(self, application=app, title="Kraplia")
        self.S, self.on_done = settings, on_done
        self.set_default_size(560, 470)
        self.set_position(Gtk.WindowPosition.CENTER)
        self.set_resizable(False)
        self.get_style_context().add_class("kwiz")
        prov = Gtk.CssProvider()
        prov.load_from_data(WIZ_CSS)
        Gtk.StyleContext.add_provider_for_screen(Gdk.Screen.get_default(), prov,
                                                 Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
        self.connect("delete-event", lambda *a: (self.on_done(False, None), False)[1])
        self.stack = Gtk.Stack()
        self.stack.set_transition_type(Gtk.StackTransitionType.SLIDE_LEFT_RIGHT)
        self.add(self.stack)
        self.build_lang_page()
        self.show_all()

    def clear(self):
        for c in self.stack.get_children():
            self.stack.remove(c)

    def box(self):
        b = Gtk.Box(orientation=Gtk.Orientation.VERTICAL, spacing=10)
        b.set_margin_start(28); b.set_margin_end(28); b.set_margin_top(24); b.set_margin_bottom(22)
        return b

    def label(self, s, cls=None, wrap=False):
        lab = Gtk.Label(label=s, xalign=0)
        lab.set_line_wrap(wrap)
        if cls:
            lab.get_style_context().add_class(cls)
        return lab

    def build_lang_page(self):
        self.clear()
        sys_code = L.system_code()
        L.set(sys_code)
        b = self.box()
        img = os.path.join(HERE, "kraplia.png")
        if os.path.exists(img):
            try:
                b.pack_start(Gtk.Image.new_from_pixbuf(GdkPixbuf.Pixbuf.new_from_file_at_scale(img, 56, 56, True)),
                             False, False, 4)
            except GLib.Error:
                pass
        b.pack_start(self.label(L.t("Оберіть мову") + ("" if sys_code == "en" else "  ·  Choose your language"),
                                "title"), False, False, 0)
        b.pack_start(self.label(L.t("Крапля — острів для Linux"), "sub"), False, False, 0)
        grid = Gtk.Grid(column_spacing=10, row_spacing=10, column_homogeneous=True)
        grid.set_margin_top(12)
        for i, name in enumerate(L.names):
            btn = Gtk.Button(label=name)
            if L.codes[i] == sys_code:
                btn.get_style_context().add_class("sys")
            btn.connect("clicked", lambda w, k=i: self.choose(k))
            grid.attach(btn, i % 2, i // 2, 1, 1)
        b.pack_start(grid, False, False, 0)
        self.stack.add(b)
        b.show_all()

    def choose(self, i):
        L.set(L.codes[i])
        self.S.lang = L.codes[i]
        city = DEFAULT_CITIES[self.S.lang]
        self.S.city, self.S.lat, self.S.lon = city
        self.build_install_page()

    def build_install_page(self):
        self.clear()
        b = self.box()
        b.pack_start(self.label(L.t("Встановлення"), "title"), False, False, 0)
        b.pack_start(self.label(L.t("Острів угорі екрана: музика, погода, буфер обміну, нотатки, таймер."), "sub", True),
                     False, False, 0)
        b.pack_start(self.label(L.t("Куди встановити")), False, False, 6)
        row = Gtk.Box(spacing=8)
        self.path = Gtk.Entry()
        self.path.set_text(os.path.join(DATA_HOME, "kraplia"))
        browse = Gtk.Button(label=L.t("Змінити…"))
        browse.connect("clicked", self.browse)
        row.pack_start(self.path, True, True, 0)
        row.pack_start(browse, False, False, 0)
        b.pack_start(row, False, False, 0)
        self.menu_cb = Gtk.CheckButton(label=L.t("Ярлик у меню програм"))
        self.menu_cb.set_active(True)
        self.auto_cb = Gtk.CheckButton(label=L.t("Запускати при вході в систему"))
        self.auto_cb.set_active(True)
        b.pack_start(self.menu_cb, False, False, 0)
        b.pack_start(self.auto_cb, False, False, 0)
        grid = Gtk.Grid(column_spacing=12, row_spacing=8)
        grid.attach(self.label(L.t("Тема")), 0, 0, 1, 1)
        self.theme_cb = Gtk.ComboBoxText()
        for th in THEMES:
            self.theme_cb.append_text(L.t(th.name))
        self.theme_cb.set_active(self.S.theme)
        self.theme_cb.set_hexpand(True)
        grid.attach(self.theme_cb, 1, 0, 1, 1)
        grid.attach(self.label(L.t("Місто погоди")), 0, 1, 1, 1)
        self.city_e = Gtk.Entry()
        self.city_e.set_text(self.S.city)
        grid.attach(self.city_e, 1, 1, 1, 1)
        b.pack_start(grid, False, False, 6)
        b.pack_start(self.label(L.t("Усе це можна змінити потім на вкладці «Вигляд»."), "sub", True), False, False, 0)
        self.err = self.label("", "sub", True)
        b.pack_start(self.err, False, False, 0)
        btns = Gtk.Box(spacing=8)
        back = Gtk.Button(label=L.t("Назад"))
        back.connect("clicked", lambda w: self.build_lang_page())
        run = Gtk.Button(label=L.t("Запустити без встановлення"))
        run.connect("clicked", lambda w: self.finish(False))
        inst = Gtk.Button(label=L.t("Встановити"))
        inst.get_style_context().add_class("accent")
        inst.connect("clicked", lambda w: self.finish(True))
        btns.pack_start(back, False, False, 0)
        btns.pack_end(inst, False, False, 0)
        btns.pack_end(run, False, False, 0)
        b.pack_end(btns, False, False, 0)
        self.stack.add(b)
        b.show_all()

    def browse(self, w):
        dlg = Gtk.FileChooserDialog(title=L.t("Оберіть папку для встановлення"), parent=self,
                                    action=Gtk.FileChooserAction.SELECT_FOLDER)
        dlg.add_buttons(L.t("Назад"), Gtk.ResponseType.CANCEL, "OK", Gtk.ResponseType.OK)
        parent = os.path.dirname(self.path.get_text().rstrip("/")) or os.path.expanduser("~")
        if os.path.isdir(parent):
            dlg.set_current_folder(parent)
        if dlg.run() == Gtk.ResponseType.OK:
            self.path.set_text(os.path.join(dlg.get_filename(), "kraplia"))
        dlg.destroy()

    def finish(self, install):
        self.S.theme = max(0, self.theme_cb.get_active())
        city = self.city_e.get_text().strip()
        if city and city != self.S.city:
            try:
                res = geocode(city)
                if res:
                    self.S.city, self.S.lat, self.S.lon = res
            except Exception:
                pass
        target = None
        if install:
            target = os.path.abspath(os.path.expanduser(self.path.get_text().strip()))
            try:
                os.makedirs(target, exist_ok=True)
                if os.path.realpath(target) != os.path.realpath(HERE):
                    for f in ("kraplia.py", "lang.json", "kraplia.png"):
                        src = os.path.join(HERE, f)
                        if os.path.exists(src):
                            shutil.copy2(src, os.path.join(target, f))
                os.chmod(os.path.join(target, "kraplia.py"), 0o755)
                if self.menu_cb.get_active():
                    os.makedirs(os.path.dirname(MENU_FILE), exist_ok=True)
                    with open(MENU_FILE, "w", encoding="utf-8") as fh:
                        fh.write(desktop_entry(target))
            except OSError as e:
                self.err.set_text(L.t("Не вдалося встановити: ") + str(e))
                return
        set_autostart(self.auto_cb.get_active(), target or HERE)
        self.S.save()
        self.on_done(True, target)


# ─────────────────────────────── application ───────────────────────────────

class App(Gtk.Application):
    def __init__(self, setup=False, lang=None):
        Gtk.Application.__init__(self, application_id=APP_ID, flags=Gio.ApplicationFlags.FLAGS_NONE)
        self.force_setup, self.lang_override = setup, lang
        self.island = None
        self.wizard = None
        self.menu = None
        self.indicator = None
        self.relaunch = None

    def do_startup(self):
        Gtk.Application.do_startup(self)
        L.load()
        self.S = Settings()
        # actions for «kraplia.py --toggle / --hide / --next-theme / --quit» (Wayland has no global hotkeys for apps)
        for name, cb in (("toggle-panel", lambda: self.island.set_expanded(not self.island.expanded)),
                         ("next-theme", lambda: self.island.set_theme(self.S.theme + 1)),
                         ("toggle-hidden", self.toggle_hidden),
                         ("quit", self.quit_app)):
            a = Gio.SimpleAction.new(name, None)
            a.connect("activate", lambda act, param, f=cb: self.island is not None and f())
            self.add_action(a)

    def do_activate(self):
        if self.island:  # second launch: show the island again
            self.island.user_hidden = False
            self.island.update_visibility()
            self.island.set_expanded(True)
            return
        if self.wizard:
            self.wizard.present()
            return
        if self.force_setup or not self.S.lang:
            self.hold()
            self.wizard = Wizard(self, self.S, self.wizard_done)
        else:
            self.start_island()

    def wizard_done(self, ok, target):
        w, self.wizard = self.wizard, None
        if w:
            w.hide()
            GLib.idle_add(w.destroy)
        if ok and target and os.path.realpath(target) != os.path.realpath(HERE):
            self.relaunch = os.path.join(target, "kraplia.py")
            self.release()
            self.quit()
            return
        if ok:
            self.start_island()
        self.release()

    def start_island(self):
        L.set(self.lang_override or self.S.lang or L.system_code())
        self.island = Island(self, self.S)
        self.rebuild_menu()
        if Keybinder is not None and not on_wayland():  # Keybinder works only on X11
            try:
                Keybinder.init()
                Keybinder.bind("<Ctrl><Alt>space", lambda *a: self.island.set_expanded(not self.island.expanded))
                Keybinder.bind("<Ctrl><Alt>t", lambda *a: self.island.set_theme(self.S.theme + 1))
                Keybinder.bind("<Ctrl><Alt>i", lambda *a: self.toggle_hidden())
            except Exception:
                pass

    def toggle_hidden(self):
        self.island.user_hidden = not self.island.user_hidden
        self.island.update_visibility()

    def rebuild_menu(self):
        m = Gtk.Menu()

        def item(label, cb):
            it = Gtk.MenuItem(label=label)
            it.connect("activate", lambda w: cb())
            m.append(it)
            return it

        item(L.t("Відкрити острів"), lambda: (setattr(self.island, "user_hidden", False),
                                              self.island.update_visibility(), self.island.set_expanded(True)))
        item(L.t("Показати острів") if self.island.user_hidden else L.t("Сховати острів  (Ctrl+Alt+I)").split("  ")[0],
             self.toggle_hidden)
        themes = Gtk.Menu()
        grp = None
        for i, th in enumerate(THEMES):
            r = Gtk.RadioMenuItem.new_with_label_from_widget(grp, L.t(th.name))
            grp = r
            r.set_active(i == self.S.theme)
            r.connect("toggled", lambda w, k=i: w.get_active() and k != self.S.theme and self.island.set_theme(k))
            themes.append(r)
        ti = Gtk.MenuItem(label=L.t("Тема  (Ctrl+Alt+T)").split("  ")[0])
        ti.set_submenu(themes)
        m.append(ti)
        langs = Gtk.Menu()
        grp = None
        for i, name in enumerate(L.names):
            r = Gtk.RadioMenuItem.new_with_label_from_widget(grp, name)
            grp = r
            r.set_active(i == L.cur)
            r.connect("toggled", lambda w, k=i: w.get_active() and k != L.cur and self.island.set_language(k))
            langs.append(r)
        li = Gtk.MenuItem(label=L.t("Мова інтерфейсу") + "  /  Language")
        li.set_submenu(langs)
        m.append(li)
        m.append(Gtk.SeparatorMenuItem())
        auto = Gtk.CheckMenuItem(label=L.t("Запускати при вході в систему"))
        auto.set_active(autostart_enabled())
        auto.connect("toggled", lambda w: set_autostart(w.get_active()))
        m.append(auto)
        item(L.t("Папка з налаштуваннями"), lambda: launch_first([["xdg-open", CONFIG_DIR]]))
        item(L.t("Встановлення") + "…", self.rerun_setup)
        m.append(Gtk.SeparatorMenuItem())
        item(L.t("Вийти"), self.quit_app)
        m.show_all()
        self.menu = m
        if AppInd is not None:
            try:
                if self.indicator is None:
                    self.indicator = AppInd.Indicator.new("kraplia", os.path.join(HERE, "kraplia.png"),
                                                          AppInd.IndicatorCategory.APPLICATION_STATUS)
                    self.indicator.set_status(AppInd.IndicatorStatus.ACTIVE)
                self.indicator.set_title(L.t("Крапля — острів для Linux"))
                self.indicator.set_menu(m)
            except Exception:
                self.indicator = None

    def popup_menu(self, event):
        if self.menu:
            self.rebuild_menu()
            self.menu.popup_at_pointer(event)

    def rerun_setup(self):
        if self.wizard:
            self.wizard.present()
            return
        self.hold()

        def done(ok, target):
            w, self.wizard = self.wizard, None
            if w:
                w.destroy()
            if ok:
                L.set(self.S.lang)
                if target and os.path.realpath(target) != os.path.realpath(HERE):
                    self.relaunch = os.path.join(target, "kraplia.py")
                    self.quit_app()
                else:
                    self.island.apply_css()
                    self.island.weather_at = 0
                    self.island.maybe_weather(True)
                    self.rebuild_menu()
            self.release()
        self.wizard = Wizard(self, self.S, done)

    def quit_app(self):
        if self.island:
            self.island.save_notes()
            self.island.stop()
        self.quit()


def main():
    args = sys.argv[1:]
    setup = "--setup" in args
    lang = None
    if "--lang" in args:
        k = args.index("--lang")
        lang = args[k + 1] if k + 1 < len(args) else None
    if "--version" in args:
        print("Kraplia " + VERSION)
        return 0
    # commands for the island that is already running
    commands = {"--toggle": "toggle-panel", "--hide": "toggle-hidden", "--next-theme": "next-theme", "--quit": "quit"}
    for flag, action in commands.items():
        if flag in args:
            remote = Gtk.Application(application_id=APP_ID, flags=Gio.ApplicationFlags.FLAGS_NONE)
            remote.register(None)
            if not remote.get_is_remote():
                print("Kraplia is not running")
                return 1
            remote.activate_action(action, None)
            Gio.bus_get_sync(Gio.BusType.SESSION, None).flush_sync(None)
            return 0
    # Wayland compositor without layer-shell: start again through XWayland
    if (GtkLayerShell is not None and on_wayland() and not layer_mode()
            and os.environ.get("KRAPLIA_BACKEND", "").lower() != "wayland" and os.environ.get("DISPLAY")):
        os.environ["GDK_BACKEND"] = "x11"
        os.execv(sys.executable, [sys.executable] + sys.argv)
    app = App(setup, lang)
    code = app.run([sys.argv[0]])
    if app.relaunch and os.path.exists(app.relaunch):
        # the old instance has released its D-Bus name, so the new copy becomes the primary instance
        subprocess.Popen([sys.executable, app.relaunch], start_new_session=True, close_fds=True)
    return code


if __name__ == "__main__":
    sys.exit(main())
