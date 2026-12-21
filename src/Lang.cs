using System.Collections.Generic;
using System.Globalization;

namespace Kraplia
{
    /// Переклади інтерфейсу. Ключ — український текст; далі en, ru, fr, de, es, pl.
    static class L
    {
        public static readonly string[] Codes = { "uk", "en", "ru", "fr", "de", "es", "pl" };
        public static readonly string[] Names = { "Українська", "English", "Русский", "Français", "Deutsch", "Español", "Polski" };
        static readonly string[] Cultures = { "uk-UA", "en-GB", "ru-RU", "fr-FR", "de-DE", "es-ES", "pl-PL" };

        public static int Cur;
        public static CultureInfo Culture = new CultureInfo("uk-UA");
        static readonly Dictionary<string, string[]> map = new Dictionary<string, string[]>();

        public static string Code { get { return Codes[Cur]; } }

        /// Тиск у мм рт. ст. звичний для української й російської; для інших — гПа.
        public static bool MmHg { get { return Cur == 0 || Cur == 2; } }

        public static void Set(string code)
        {
            Cur = 0;
            for (int i = 0; i < Codes.Length; i++) if (Codes[i] == code) Cur = i;
            try { Culture = new CultureInfo(Cultures[Cur]); } catch { Culture = CultureInfo.InvariantCulture; }
        }

        /// Мова Windows, якщо вона серед підтримуваних.
        public static string SystemCode()
        {
            string sys = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            foreach (var c in Codes) if (c == sys) return c;
            return "en";
        }

        public static string T(string uk)
        {
            if (Cur == 0 || uk == null) return uk;
            string[] v;
            return map.TryGetValue(uk, out v) ? v[Cur - 1] : uk;
        }

        static void A(params string[] s)
        {
            var t = new string[6];
            for (int i = 0; i < 6; i++) t[i] = s[i + 1];
            map[s[0]] = t;
        }

        static L()
        {
            //   українська                       english                     русский                       français                        deutsch                        español                        polski
            // вкладки
            A("Головна", "Home", "Главная", "Accueil", "Start", "Inicio", "Start");
            A("Погода", "Weather", "Погода", "Météo", "Wetter", "Tiempo", "Pogoda");
            A("Буфер обміну", "Clipboard", "Буфер обмена", "Presse-papiers", "Zwischenablage", "Portapapeles", "Schowek");
            A("Нотатки", "Notes", "Заметки", "Notes", "Notizen", "Notas", "Notatki");
            A("Таймер", "Timer", "Таймер", "Minuteur", "Timer", "Temporizador", "Minutnik");
            A("Система", "System", "Система", "Système", "System", "Sistema", "System");
            A("Вигляд", "Appearance", "Внешний вид", "Apparence", "Aussehen", "Apariencia", "Wygląd");

            // теми
            A("Класика", "Classic", "Классика", "Classique", "Klassisch", "Clásico", "Klasyczny");
            A("Графіт", "Graphite", "Графит", "Graphite", "Graphit", "Grafito", "Grafit");
            A("Неон", "Neon", "Неон", "Néon", "Neon", "Neón", "Neon");
            A("Океан", "Ocean", "Океан", "Océan", "Ozean", "Océano", "Ocean");
            A("Захід", "Sunset", "Закат", "Couchant", "Abendrot", "Atardecer", "Zachód");
            A("Ліс", "Forest", "Лес", "Forêt", "Wald", "Bosque", "Las");
            A("Сакура", "Sakura", "Сакура", "Sakura", "Sakura", "Sakura", "Sakura");
            A("Скло", "Glass", "Стекло", "Verre", "Glas", "Cristal", "Szkło");
            A("Світла", "Light", "Светлая", "Clair", "Hell", "Claro", "Jasny");
            A("Своя", "Custom", "Своя", "Perso", "Eigene", "Propia", "Własny");

            // пілюля й активності
            A("Час вийшов!", "Time's up!", "Время вышло!", "Temps écoulé !", "Zeit ist um!", "¡Se acabó el tiempo!", "Czas minął!");
            A("закрити", "close", "закрыть", "fermer", "schließen", "cerrar", "zamknij");
            A("Гучність", "Volume", "Громкость", "Volume", "Lautstärke", "Volumen", "Głośność");
            A("вимк.", "off", "выкл.", "coupé", "aus", "silencio", "wył.");
            A("Caps Lock увімкнено", "Caps Lock on", "Caps Lock включён", "Verr. Maj activé", "Feststelltaste an", "Bloq Mayús activado", "Caps Lock włączony");
            A("Caps Lock вимкнено", "Caps Lock off", "Caps Lock выключен", "Verr. Maj désactivé", "Feststelltaste aus", "Bloq Mayús desactivado", "Caps Lock wyłączony");
            A("Заряджання", "Charging", "Зарядка", "En charge", "Wird geladen", "Cargando", "Ładowanie");
            A("Від батареї", "On battery", "От батареи", "Sur batterie", "Akkubetrieb", "Con batería", "Na baterii");
            A("Низький заряд", "Low battery", "Низкий заряд", "Batterie faible", "Akku schwach", "Batería baja", "Niski poziom baterii");
            A("Скопійовано", "Copied", "Скопировано", "Copié", "Kopiert", "Copiado", "Skopiowano");
            A("Скопійовано знову", "Copied again", "Скопировано снова", "Recopié", "Erneut kopiert", "Copiado de nuevo", "Skopiowano ponownie");
            A("Скопійовано зображення", "Image copied", "Скопировано изображение", "Image copiée", "Bild kopiert", "Imagen copiada", "Skopiowano obraz");
            A("Скопійовано файлів: ", "Files copied: ", "Скопировано файлов: ", "Fichiers copiés : ", "Dateien kopiert: ", "Archivos copiados: ", "Skopiowano plików: ");
            A("Тема: ", "Theme: ", "Тема: ", "Thème : ", "Design: ", "Tema: ", "Motyw: ");

            // головна
            A("Нічого не грає", "Nothing playing", "Ничего не играет", "Rien en lecture", "Keine Wiedergabe", "No se reproduce nada", "Nic nie gra");
            A("Без назви", "Untitled", "Без названия", "Sans titre", "Ohne Titel", "Sin título", "Bez tytułu");
            A("Шукаю текст…", "Looking for lyrics…", "Ищу текст…", "Recherche des paroles…", "Suche Liedtext…", "Buscando la letra…", "Szukam tekstu…");
            A("Медіапрогравач", "Media Player", "Медиаплеер", "Lecteur multimédia", "Medienwiedergabe", "Reproductor", "Odtwarzacz");
            A("Яндекс Музика", "Yandex Music", "Яндекс Музыка", "Yandex Music", "Yandex Music", "Yandex Music", "Yandex Music");
            A("Погода…", "Weather…", "Погода…", "Météo…", "Wetter…", "Tiempo…", "Pogoda…");
            A("ЦП", "CPU", "ЦП", "CPU", "CPU", "CPU", "CPU");
            A("ОЗП", "RAM", "ОЗУ", "RAM", "RAM", "RAM", "RAM");
            A("Заряд", "Charge", "Заряд", "Charge", "Laden", "Carga", "Ładow.");
            A("Батарея", "Battery", "Батарея", "Batterie", "Akku", "Batería", "Bateria");
            A("Живл.", "Power", "Питание", "Secteur", "Strom", "Energía", "Zasil.");
            A("мережа", "AC", "сеть", "secteur", "Netz", "red", "sieć");
            A("Мова", "Lang", "Язык", "Langue", "Sprache", "Idioma", "Język");

            // погода
            A("Завантажую погоду…", "Loading weather…", "Загружаю погоду…", "Chargement de la météo…", "Wetter wird geladen…", "Cargando el tiempo…", "Ładuję pogodę…");
            A("Немає з'єднання", "No connection", "Нет соединения", "Pas de connexion", "Keine Verbindung", "Sin conexión", "Brak połączenia");
            A("Оновити", "Refresh", "Обновить", "Actualiser", "Aktualisieren", "Actualizar", "Odśwież");
            A("Відчувається як ", "Feels like ", "Ощущается как ", "Ressenti ", "Gefühlt ", "Sensación ", "Odczuwalna ");
            A("Вітер", "Wind", "Ветер", "Vent", "Wind", "Viento", "Wiatr");
            A(" м/с", " m/s", " м/с", " m/s", " m/s", " m/s", " m/s");
            A("Вологість", "Humidity", "Влажность", "Humidité", "Feuchte", "Humedad", "Wilgotność");
            A("волого", "humid", "влажно", "humide", "feucht", "húmedo", "wilgotno");
            A("сухо", "dry", "сухо", "sec", "trocken", "seco", "sucho");
            A("комфортно", "comfortable", "комфортно", "agréable", "angenehm", "agradable", "komfortowo");
            A("Тиск", "Pressure", "Давление", "Pression", "Luftdruck", "Presión", "Ciśnienie");
            A("мм рт. ст.", "hPa", "мм рт. ст.", "hPa", "hPa", "hPa", "hPa");
            A("Схід сонця", "Sunrise", "Восход", "Lever du soleil", "Sonnenaufgang", "Amanecer", "Wschód słońca");
            A("захід ", "sunset ", "закат ", "coucher ", "Untergang ", "ocaso ", "zachód ");
            A("Зараз", "Now", "Сейчас", "Maint.", "Jetzt", "Ahora", "Teraz");
            A("Сьогодні", "Today", "Сегодня", "Aujourd'hui", "Heute", "Hoy", "Dziś");
            A("Завтра", "Tomorrow", "Завтра", "Demain", "Morgen", "Mañana", "Jutro");
            A("Ясно", "Clear", "Ясно", "Dégagé", "Klar", "Despejado", "Bezchmurnie");
            A("Переважно ясно", "Mostly clear", "Преимущественно ясно", "Plutôt dégagé", "Überwiegend klar", "Mayormente despejado", "Przeważnie pogodnie");
            A("Мінлива хмарність", "Partly cloudy", "Переменная облачность", "Partiellement nuageux", "Teilweise bewölkt", "Parcialmente nublado", "Częściowe zachmurzenie");
            A("Хмарно", "Cloudy", "Облачно", "Nuageux", "Bewölkt", "Nublado", "Pochmurno");
            A("Туман", "Fog", "Туман", "Brouillard", "Nebel", "Niebla", "Mgła");
            A("Мряка", "Drizzle", "Морось", "Bruine", "Niesel", "Llovizna", "Mżawka");
            A("Дощ", "Rain", "Дождь", "Pluie", "Regen", "Lluvia", "Deszcz");
            A("Крижаний дощ", "Freezing rain", "Ледяной дождь", "Pluie verglaçante", "Eisregen", "Lluvia helada", "Marznący deszcz");
            A("Сніг", "Snow", "Снег", "Neige", "Schnee", "Nieve", "Śnieg");
            A("Злива", "Showers", "Ливень", "Averses", "Schauer", "Chubascos", "Ulewa");
            A("Снігопад", "Snow showers", "Снегопад", "Averses de neige", "Schneeschauer", "Nevadas", "Opady śniegu");
            A("Гроза", "Thunderstorm", "Гроза", "Orage", "Gewitter", "Tormenta", "Burza");
            A("Пн", "N", "С", "N", "N", "N", "Pn");
            A("ПнСх", "NE", "СВ", "NE", "NO", "NE", "PnW");
            A("Сх", "E", "В", "E", "O", "E", "W");
            A("ПдСх", "SE", "ЮВ", "SE", "SO", "SE", "PdW");
            A("Пд", "S", "Ю", "S", "S", "S", "Pd");
            A("ПдЗх", "SW", "ЮЗ", "SO", "SW", "SO", "PdZ");
            A("Зх", "W", "З", "O", "W", "O", "Z");
            A("ПнЗх", "NW", "СЗ", "NO", "NW", "NO", "PnZ");

            // буфер, нотатки
            A("Порожньо", "Empty", "Пусто", "Vide", "Leer", "Vacío", "Pusto");
            A("Записів: ", "Items: ", "Записей: ", "Éléments : ", "Einträge: ", "Elementos: ", "Wpisów: ");
            A("Скопіюйте текст — він з'явиться тут", "Copy some text — it will appear here", "Скопируйте текст — он появится здесь", "Copiez du texte — il apparaîtra ici", "Kopieren Sie Text — er erscheint hier", "Copia un texto — aparecerá aquí", "Skopiuj tekst — pojawi się tutaj");
            A("Клік — скопіювати знову · правий клік — видалити", "Click to copy again · right-click to delete", "Клик — скопировать снова · правый клик — удалить", "Clic : recopier · clic droit : supprimer", "Klick: erneut kopieren · Rechtsklick: löschen", "Clic: volver a copiar · clic derecho: borrar", "Klik — skopiuj ponownie · prawy klik — usuń");
            A("Очистити", "Clear", "Очистить", "Effacer", "Leeren", "Borrar", "Wyczyść");
            A("копіювати", "copy", "копировать", "copier", "kopieren", "copiar", "kopiuj");
            A("щойно", "just now", "только что", "à l'instant", "gerade eben", "ahora mismo", "przed chwilą");
            A(" хв", " min", " мин", " min", " Min.", " min", " min");
            A(" год", " h", " ч", " h", " Std.", " h", " godz.");
            A("Зберігаються автоматично", "Saved automatically", "Сохраняются автоматически", "Enregistrées automatiquement", "Automatisch gespeichert", "Se guardan automáticamente", "Zapisywane automatycznie");
            A("Копіювати", "Copy", "Копировать", "Copier", "Kopieren", "Copiar", "Kopiuj");
            A("Напишіть тут що завгодно…", "Write anything here…", "Напишите здесь что угодно…", "Écrivez ce que vous voulez…", "Schreiben Sie hier etwas…", "Escribe lo que quieras…", "Napisz tu cokolwiek…");

            // таймер
            A("Секундомір", "Stopwatch", "Секундомер", "Chronomètre", "Stoppuhr", "Cronómetro", "Stoper");
            A("секундомір", "stopwatch", "секундомер", "chronomètre", "Stoppuhr", "cronómetro", "stoper");
            A("таймер", "timer", "таймер", "minuteur", "Timer", "temporizador", "minutnik");
            A("на паузі", "paused", "на паузе", "en pause", "pausiert", "en pausa", "wstrzymany");
            A("до кінця", "remaining", "осталось", "restant", "verbleibend", "restante", "pozostało");
            A("+1 хв", "+1 min", "+1 мин", "+1 min", "+1 Min.", "+1 min", "+1 min");
            A("+5 хв", "+5 min", "+5 мин", "+5 min", "+5 Min.", "+5 min", "+5 min");
            A("−1 хв", "−1 min", "−1 мин", "−1 min", "−1 Min.", "−1 min", "−1 min");
            A("Секундомір працює і тоді,", "The stopwatch keeps running", "Секундомер работает и тогда,", "Le chronomètre continue même", "Die Stoppuhr läuft weiter,", "El cronómetro sigue contando", "Stoper działa także wtedy,");
            A("коли острів згорнуто — час видно", "when the island is collapsed —", "когда остров свёрнут — время видно", "quand l'île est réduite —", "auch wenn die Insel zu ist —", "con la isla plegada —", "gdy wyspa jest zwinięta — czas widać");
            A("прямо в пілюлі.", "the time shows right in the pill.", "прямо в пилюле.", "le temps s'affiche dans la pilule.", "die Zeit steht in der Pille.", "el tiempo se ve en la píldora.", "prosto w pigułce.");
            A("Старт", "Start", "Старт", "Démarrer", "Start", "Iniciar", "Start");
            A("Пауза", "Pause", "Пауза", "Pause", "Pause", "Pausa", "Pauza");
            A("Скинути", "Reset", "Сбросить", "Réinitialiser", "Zurücksetzen", "Reiniciar", "Resetuj");

            // система
            A("Процесор", "CPU", "Процессор", "Processeur", "Prozessor", "Procesador", "Procesor");
            A(" з ", " of ", " из ", " sur ", " von ", " de ", " z ");
            A(" ГБ", " GB", " ГБ", " Go", " GB", " GB", " GB");
            A("Диск: ", "Disk: ", "Диск: ", "Disque : ", "Laufwerk: ", "Disco: ", "Dysk: ");
            A(" ГБ вільно", " GB free", " ГБ свободно", " Go libres", " GB frei", " GB libres", " GB wolne");
            A("Заряджається", "Charging", "Заряжается", "En charge", "Lädt", "Cargando", "Ładuje się");
            A("Крапля, МБ ОЗП", "Kraplia, MB RAM", "Крапля, МБ ОЗУ", "Kraplia, Mo RAM", "Kraplia, MB RAM", "Kraplia, MB RAM", "Kraplia, MB RAM");
            A(" д ", " d ", " д ", " j ", " T. ", " d ", " d ");
            A(" год ", " h ", " ч ", " h ", " Std. ", " h ", " godz. ");
            A("    ·    Працює ", "    ·    Up ", "    ·    Работает ", "    ·    Actif depuis ", "    ·    Läuft seit ", "    ·    Encendido ", "    ·    Działa ");
            A("    ·    Крапля ", "    ·    Kraplia ", "    ·    Крапля ", "    ·    Kraplia ", "    ·    Kraplia ", "    ·    Kraplia ", "    ·    Kraplia ");
            A(" МБ", " MB", " МБ", " Mo", " MB", " MB", " MB");
            A(" МБ/с", " MB/s", " МБ/с", " Mo/s", " MB/s", " MB/s", " MB/s");
            A(" КБ/с", " KB/s", " КБ/с", " Ko/s", " KB/s", " KB/s", " KB/s");
            A("Знімок екрана", "Screenshot", "Снимок экрана", "Capture", "Screenshot", "Captura", "Zrzut ekranu");
            A("Запис екрана", "Record screen", "Запись экрана", "Enregistrer", "Aufnahme", "Grabar pantalla", "Nagraj ekran");
            A("Мікшер", "Mixer", "Микшер", "Mélangeur", "Mixer", "Mezclador", "Mikser");
            A("Калькулятор", "Calculator", "Калькулятор", "Calculatrice", "Rechner", "Calculadora", "Kalkulator");
            A("Диспетчер", "Task Manager", "Диспетчер", "Gestionnaire", "Task-Manager", "Administrador", "Menedżer");
            A("Заблокувати", "Lock", "Заблокировать", "Verrouiller", "Sperren", "Bloquear", "Zablokuj");

            // вигляд
            A("Ctrl+Alt+T — наступна тема", "Ctrl+Alt+T — next theme", "Ctrl+Alt+T — следующая тема", "Ctrl+Alt+T — thème suivant", "Strg+Alt+T — nächstes Design", "Ctrl+Alt+T — tema siguiente", "Ctrl+Alt+T — następny motyw");
            A("Свій фон", "Background", "Свой фон", "Fond", "Hintergrund", "Fondo", "Tło");
            A("Свій акцент", "Accent", "Свой акцент", "Accent", "Akzent", "Acento", "Akcent");
            A("Прозорість ", "Transparency ", "Прозрачность ", "Transparence ", "Transparenz ", "Transparencia ", "Przezroczyst. ");
            A("Масштаб ", "Scale ", "Масштаб ", "Échelle ", "Größe ", "Escala ", "Skala ");
            A("Секунди на годиннику", "Seconds on clock", "Секунды на часах", "Secondes à l'horloge", "Sekunden anzeigen", "Segundos en el reloj", "Sekundy na zegarze");
            A("Персонаж «Очі»", "“Eyes” character", "Персонаж «Глаза»", "Personnage « Yeux »", "Figur „Augen“", "Personaje «Ojos»", "Postać „Oczy”");
            A("Погода в пілюлі", "Weather in the pill", "Погода в пилюле", "Météo dans la pilule", "Wetter in der Pille", "Tiempo en la píldora", "Pogoda w pigułce");
            A("Форма «виріз» (як MacBook)", "Notch shape (MacBook)", "Форма «вырез» (MacBook)", "Forme encoche (MacBook)", "Notch-Form (MacBook)", "Forma muesca (MacBook)", "Kształt notcha (MacBook)");
            A("Текст пісень", "Song lyrics", "Тексты песен", "Paroles", "Liedtexte", "Letras", "Teksty piosenek");
            A("Рядок пісні в пілюлі", "Lyric line in the pill", "Строка песни в пилюле", "Paroles dans la pilule", "Liedzeile in der Pille", "Letra en la píldora", "Tekst w pigułce");
            A("Ховати в іграх і фільмах", "Hide in games & movies", "Скрывать в играх и кино", "Masquer en jeu / vidéo", "In Spielen ausblenden", "Ocultar en juegos/vídeos", "Ukryj w grach i filmach");
            A("Відкривати кліком", "Open on click", "Открывать кликом", "Ouvrir au clic", "Per Klick öffnen", "Abrir con clic", "Otwieraj kliknięciem");
            A("Місто погоди", "Weather city", "Город погоды", "Ville météo", "Wetter-Stadt", "Ciudad", "Miasto pogody");
            A("Шукаю…", "Searching…", "Ищу…", "Recherche…", "Suche…", "Buscando…", "Szukam…");
            A("Місто не знайдено", "City not found", "Город не найден", "Ville introuvable", "Stadt nicht gefunden", "Ciudad no encontrada", "Nie znaleziono miasta");
            A("Автозапуск", "Autostart", "Автозапуск", "Au démarrage", "Autostart", "Al iniciar", "Autostart");

            // трей
            A("Крапля — острів для Windows", "Kraplia — island for Windows", "Крапля — остров для Windows", "Kraplia — l'île pour Windows", "Kraplia — Insel für Windows", "Kraplia — isla para Windows", "Kraplia — wyspa dla Windows");
            A("Відкрити острів", "Open island", "Открыть остров", "Ouvrir l'île", "Insel öffnen", "Abrir la isla", "Otwórz wyspę");
            A("Показати острів", "Show island", "Показать остров", "Afficher l'île", "Insel anzeigen", "Mostrar la isla", "Pokaż wyspę");
            A("Сховати острів  (Ctrl+Alt+I)", "Hide island  (Ctrl+Alt+I)", "Скрыть остров  (Ctrl+Alt+I)", "Masquer l'île  (Ctrl+Alt+I)", "Insel ausblenden  (Strg+Alt+I)", "Ocultar la isla  (Ctrl+Alt+I)", "Ukryj wyspę  (Ctrl+Alt+I)");
            A("Тема  (Ctrl+Alt+T)", "Theme  (Ctrl+Alt+T)", "Тема  (Ctrl+Alt+T)", "Thème  (Ctrl+Alt+T)", "Design  (Strg+Alt+T)", "Tema  (Ctrl+Alt+T)", "Motyw  (Ctrl+Alt+T)");
            A("Мова інтерфейсу", "Language", "Язык", "Langue", "Sprache", "Idioma", "Język");
            A("Запускати разом з Windows", "Start with Windows", "Запускать вместе с Windows", "Lancer avec Windows", "Mit Windows starten", "Iniciar con Windows", "Uruchamiaj z Windows");
            A("Папка з налаштуваннями", "Settings folder", "Папка с настройками", "Dossier des réglages", "Einstellungsordner", "Carpeta de ajustes", "Folder ustawień");
            A("Вийти", "Quit", "Выйти", "Quitter", "Beenden", "Salir", "Zakończ");

            // майстер встановлення
            A("Оберіть мову", "Choose your language", "Выберите язык", "Choisissez votre langue", "Sprache wählen", "Elige tu idioma", "Wybierz język");
            A("Встановлення", "Setup", "Установка", "Installation", "Installation", "Instalación", "Instalacja");
            A("Острів угорі екрана: музика, погода, буфер обміну, нотатки, таймер.", "An island at the top of your screen: music, weather, clipboard, notes, timer.", "Остров вверху экрана: музыка, погода, буфер обмена, заметки, таймер.", "Une île en haut de l'écran : musique, météo, presse-papiers, notes, minuteur.", "Eine Insel oben am Bildschirm: Musik, Wetter, Zwischenablage, Notizen, Timer.", "Una isla en la parte superior: música, tiempo, portapapeles, notas, temporizador.", "Wyspa u góry ekranu: muzyka, pogoda, schowek, notatki, minutnik.");
            A("Куди встановити", "Install location", "Куда установить", "Dossier d'installation", "Installationsort", "Ubicación de instalación", "Lokalizacja instalacji");
            A("Змінити…", "Browse…", "Изменить…", "Parcourir…", "Durchsuchen…", "Examinar…", "Przeglądaj…");
            A("Оберіть папку для встановлення", "Choose an installation folder", "Выберите папку для установки", "Choisissez un dossier d'installation", "Installationsordner wählen", "Elige una carpeta de instalación", "Wybierz folder instalacji");
            A("Ярлик на робочому столі", "Desktop shortcut", "Ярлык на рабочем столе", "Raccourci sur le bureau", "Desktop-Verknüpfung", "Acceso directo en el escritorio", "Skrót na pulpicie");
            A("Ярлик у меню «Пуск»", "Start menu shortcut", "Ярлык в меню «Пуск»", "Raccourci dans le menu Démarrer", "Startmenü-Verknüpfung", "Acceso en el menú Inicio", "Skrót w menu Start");
            A("Тема", "Theme", "Тема", "Thème", "Design", "Tema", "Motyw");
            A("Встановити", "Install", "Установить", "Installer", "Installieren", "Instalar", "Zainstaluj");
            A("Запустити без встановлення", "Run without installing", "Запустить без установки", "Lancer sans installer", "Ohne Installation starten", "Ejecutar sin instalar", "Uruchom bez instalacji");
            A("Назад", "Back", "Назад", "Retour", "Zurück", "Atrás", "Wstecz");
            A("Не вдалося встановити: ", "Installation failed: ", "Не удалось установить: ", "Échec de l'installation : ", "Installation fehlgeschlagen: ", "Error de instalación: ", "Instalacja nie powiodła się: ");
            // лише для Linux-версії
            A("Ярлик у меню програм", "App menu entry", "Ярлык в меню программ", "Entrée dans le menu", "Eintrag im Anwendungsmenü", "Entrada en el menú", "Skrót w menu aplikacji");
            A("Запускати при вході в систему", "Start on login", "Запускать при входе в систему", "Lancer à l'ouverture de session", "Bei Anmeldung starten", "Iniciar al iniciar sesión", "Uruchamiaj po zalogowaniu");
            // 1.2: музика, пошук, ігровий режим, дзвінки, Claude Code, віджети, сніг
            A("Музика", "Music", "Музыка", "Musique", "Musik", "Música", "Muzyka");
            A("Текст не знайдено", "No lyrics found", "Текст не найден", "Paroles introuvables", "Kein Songtext gefunden", "Letra no encontrada", "Nie znaleziono tekstu");
            A("Пошук", "Search", "Поиск", "Recherche", "Suche", "Buscar", "Szukaj");
            A("пошук", "search", "поиск", "recherche", "Suche", "buscar", "szukaj");
            A("тема", "theme", "тема", "thème", "Design", "tema", "motyw");
            A("сховати", "hide", "скрыть", "masquer", "ausblenden", "ocultar", "ukryj");
            A("Програма, таймер, 2+2…", "App, timer, 2+2…", "Программа, таймер, 2+2…", "Appli, minuteur, 2+2…", "App, Timer, 2+2…", "App, temporizador, 2+2…", "Aplikacja, minutnik, 2+2…");
            A("Таймер на 5 хвилин", "5-minute timer", "Таймер на 5 минут", "Minuteur de 5 minutes", "5-Minuten-Timer", "Temporizador de 5 minutos", "Minutnik na 5 minut");
            A("Таймер на {0} хв", "{0}-minute timer", "Таймер на {0} мин", "Minuteur de {0} min", "{0}-Minuten-Timer", "Temporizador de {0} min", "Minutnik na {0} min");
            A("Параметри Windows", "Windows Settings", "Параметры Windows", "Paramètres Windows", "Windows-Einstellungen", "Configuración de Windows", "Ustawienia systemu Windows");
            A("Enter — скопіювати", "Enter — copy", "Enter — скопировать", "Entrée — copier", "Enter — kopieren", "Intro — copiar", "Enter — kopiuj");
            A("Будильник", "Alarm", "Будильник", "Alarme", "Wecker", "Alarma", "Budzik");
            A("Годинник Windows", "Windows Clock", "Часы Windows", "Horloge Windows", "Windows-Uhr", "Reloj de Windows", "Zegar Windows");
            A("Програма", "App", "Программа", "Appli", "App", "App", "Aplikacja");
            A("Знайти «{0}» в інтернеті", "Search the web for “{0}”", "Найти «{0}» в интернете", "Rechercher « {0} » sur le web", "„{0}“ im Web suchen", "Buscar «{0}» en la web", "Szukaj „{0}” w internecie");
            A("Готово — Claude чекає на вас", "Done — Claude is waiting for you", "Готово — Claude ждёт вас", "Terminé — Claude vous attend", "Fertig — Claude wartet auf dich", "Listo — Claude te espera", "Gotowe — Claude na Ciebie czeka");
            A("Claude потребує вашої уваги", "Claude needs your attention", "Claude нужно ваше внимание", "Claude a besoin de vous", "Claude braucht deine Aufmerksamkeit", "Claude necesita tu atención", "Claude potrzebuje Twojej uwagi");
            A("Не вдалося підключити Claude Code", "Couldn't connect Claude Code", "Не удалось подключить Claude Code", "Impossible de connecter Claude Code", "Claude Code konnte nicht verbunden werden", "No se pudo conectar Claude Code", "Nie udało się połączyć Claude Code");
            A("Claude Code підключено", "Claude Code connected", "Claude Code подключён", "Claude Code connecté", "Claude Code verbunden", "Claude Code conectado", "Claude Code połączony");
            A("Claude Code уже підключено", "Claude Code is already connected", "Claude Code уже подключён", "Claude Code est déjà connecté", "Claude Code ist bereits verbunden", "Claude Code ya está conectado", "Claude Code jest już połączony");
            A("Підключити Claude Code", "Connect Claude Code", "Подключить Claude Code", "Connecter Claude Code", "Claude Code verbinden", "Conectar Claude Code", "Połącz Claude Code");
            A("Сповіщення Claude Code на острові", "Claude Code alerts on the island", "Уведомления Claude Code на острове", "Alertes Claude Code sur l'île", "Claude-Code-Hinweise auf der Insel", "Avisos de Claude Code en la isla", "Powiadomienia Claude Code na wyspie");
            A("Підключити", "Connect", "Подключить", "Connecter", "Verbinden", "Conectar", "Połącz");
            A("Сховати віджети", "Hide widgets", "Скрыть виджеты", "Masquer les widgets", "Widgets ausblenden", "Ocultar widgets", "Ukryj widżety");
            A("Віджети на робочому столі", "Desktop widgets", "Виджеты на рабочем столе", "Widgets sur le bureau", "Desktop-Widgets", "Widgets en el escritorio", "Widżety na pulpicie");
            A("НАВАНТАЖЕННЯ", "LOAD", "НАГРУЗКА", "CHARGE", "AUSLASTUNG", "CARGA", "OBCIĄŻENIE");
            A("Відеокарта", "GPU", "Видеокарта", "Carte graphique", "Grafikkarte", "Tarjeta gráfica", "Karta graficzna");
            A("Пам'ять", "Memory", "Память", "Mémoire", "Speicher", "Memoria", "Pamięć");
            A("ГП", "GPU", "ГП", "GPU", "GPU", "GPU", "GPU");
            A("Темна тема", "Dark mode", "Тёмная тема", "Mode sombre", "Dunkelmodus", "Modo oscuro", "Tryb ciemny");
            A("Мікрофон", "Microphone", "Микрофон", "Micro", "Mikrofon", "Micrófono", "Mikrofon");
            A("Ще", "More", "Ещё", "Plus", "Mehr", "Más", "Więcej");
            A("Ще налаштування", "More settings", "Ещё настройки", "Plus de réglages", "Weitere Einstellungen", "Más ajustes", "Więcej ustawień");
            A("Ігровий режим (FPS)", "Game mode (FPS)", "Игровой режим (FPS)", "Mode jeu (FPS)", "Spielmodus (FPS)", "Modo juego (FPS)", "Tryb gry (FPS)");
            A("Тягнеться до курсора", "Reaches for the cursor", "Тянется к курсору", "Suit le curseur", "Folgt dem Mauszeiger", "Sigue al cursor", "Sięga do kursora");
            A("Сніг: авто (грудень–січень)", "Snow: auto (Dec–Jan)", "Снег: авто (декабрь–январь)", "Neige : auto (déc.–janv.)", "Schnee: auto (Dez.–Jan.)", "Nieve: auto (dic.–ene.)", "Śnieg: auto (grudzień–styczeń)");
            A("Головна порожня. Натисніть олівець угорі, щоб додати блоки.", "Home is empty. Click the pencil at the top to add blocks.", "Главная пуста. Нажмите карандаш вверху, чтобы добавить блоки.", "L'accueil est vide. Cliquez sur le crayon en haut pour ajouter des blocs.", "Die Startseite ist leer. Klicken Sie oben auf den Stift, um Blöcke hinzuzufügen.", "Inicio está vacío. Pulsa el lápiz de arriba para añadir bloques.", "Strona główna jest pusta. Kliknij ołówek u góry, aby dodać bloki.");
            A("Музика, годинник і погода", "Music, clock and weather", "Музыка, часы и погода", "Musique, horloge et météo", "Musik, Uhr und Wetter", "Música, reloj y tiempo", "Muzyka, zegar i pogoda");
            A("Програми швидкого запуску", "Quick-launch apps", "Программы быстрого запуска", "Applications à lancement rapide", "Schnellstart-Apps", "Apps de inicio rápido", "Aplikacje szybkiego uruchamiania");
            A("Знімки екрана", "Screenshots", "Снимки экрана", "Captures d'écran", "Screenshots", "Capturas de pantalla", "Zrzuty ekranu");
            A("Показники системи", "System stats", "Показатели системы", "Indicateurs système", "Systemwerte", "Datos del sistema", "Wskaźniki systemu");
            A("Що показувати на головній", "What to show on Home", "Что показывать на главной", "Quoi afficher sur l'accueil", "Was auf der Startseite angezeigt wird", "Qué mostrar en Inicio", "Co pokazywać na stronie głównej");
            A("Готово", "Done", "Готово", "Terminé", "Fertig", "Listo", "Gotowe");
            A("Як було", "Reset", "Как было", "Réinitialiser", "Zurücksetzen", "Restablecer", "Przywróć");
            A("Параметри", "Settings", "Параметры", "Paramètres", "Einstellungen", "Configuración", "Ustawienia");
            A("Додати програму", "Add an app", "Добавить программу", "Ajouter une application", "App hinzufügen", "Añadir app", "Dodaj aplikację");
            A("Програми", "Programs", "Программы", "Programmes", "Programme", "Programas", "Programy");
            A("Усі файли", "All files", "Все файлы", "Tous les fichiers", "Alle Dateien", "Todos los archivos", "Wszystkie pliki");
            A("Не вдалося запустити", "Couldn't start", "Не удалось запустить", "Impossible de lancer", "Start fehlgeschlagen", "No se pudo abrir", "Nie udało się uruchomić");
            A("Вліво", "Move left", "Влево", "Vers la gauche", "Nach links", "A la izquierda", "W lewo");
            A("Вправо", "Move right", "Вправо", "Vers la droite", "Nach rechts", "A la derecha", "W prawo");
            A("Прибрати з головної", "Remove from Home", "Убрать с главной", "Retirer de l'accueil", "Von Startseite entfernen", "Quitar de Inicio", "Usuń ze strony głównej");
            A("Область", "Area", "Область", "Zone", "Bereich", "Área", "Obszar");
            A("Весь екран", "Full screen", "Весь экран", "Plein écran", "Ganzer Bildschirm", "Pantalla completa", "Cały ekran");
            A("Папка знімків", "Screenshots folder", "Папка снимков", "Dossier des captures", "Screenshot-Ordner", "Carpeta de capturas", "Folder zrzutów");
            A("Знімок скопійовано", "Screenshot copied", "Снимок скопирован", "Capture copiée", "Screenshot kopiert", "Captura copiada", "Zrzut skopiowany");
            A("Знімок", "Screenshot", "Снимок", "Capture", "Screenshot", "Captura", "Zrzut");
            A("Знімок збережено в «Зображення»", "Screenshot saved to Pictures", "Снимок сохранён в «Изображения»", "Capture enregistrée dans Images", "Screenshot in „Bilder“ gespeichert", "Captura guardada en Imágenes", "Zrzut zapisany w Obrazach");
            A("Виділіть область для знімка · Esc — вийти", "Select an area to capture · Esc to exit", "Выделите область для снимка · Esc — выйти", "Sélectionnez une zone · Échap pour quitter", "Bereich auswählen · Esc zum Beenden", "Selecciona un área · Esc para salir", "Zaznacz obszar · Esc, aby wyjść");
            A("Олівець", "Pen", "Карандаш", "Crayon", "Stift", "Lápiz", "Ołówek");
            A("Стрілка", "Arrow", "Стрелка", "Flèche", "Pfeil", "Flecha", "Strzałka");
            A("Рамка", "Box", "Рамка", "Cadre", "Rahmen", "Marco", "Ramka");
            A("Маркер", "Highlighter", "Маркер", "Surligneur", "Textmarker", "Marcador", "Zakreślacz");
            A("Сховати зайве", "Hide details", "Скрыть лишнее", "Masquer", "Verpixeln", "Ocultar", "Ukryj");
            A("Текст", "Text", "Текст", "Texte", "Text", "Texto", "Tekst");
            A("Скопіювати", "Copy", "Копировать", "Copier", "Kopieren", "Copiar", "Kopiuj");
            A("увімкнено", "on", "включён", "activé", "an", "activado", "włączony");
            A("У буфері немає тексту", "No text in the clipboard", "В буфере нет текста", "Pas de texte dans le presse-papiers", "Kein Text in der Zwischenablage", "No hay texto en el portapapeles", "Brak tekstu w schowku");
            A("скопійовано", "copied", "скопировано", "copié", "kopiert", "copiado", "skopiowano");
            A("Виділіть область з текстом · Esc — вийти", "Select an area with text · Esc to exit", "Выделите область с текстом · Esc — выйти", "Sélectionnez une zone de texte · Échap pour quitter", "Bereich mit Text auswählen · Esc zum Beenden", "Selecciona un área con texto · Esc para salir", "Zaznacz obszar z tekstem · Esc — wyjście");
            A("Розпізнаю текст…", "Reading text…", "Распознаю текст…", "Lecture du texte…", "Text wird erkannt…", "Leyendo texto…", "Rozpoznaję tekst…");
            A("Не вдалося розпізнати текст", "Couldn't read the text", "Не удалось распознать текст", "Impossible de lire le texte", "Text konnte nicht erkannt werden", "No se pudo leer el texto", "Nie udało się rozpoznać tekstu");
            A("Тексту не знайдено", "No text found", "Текст не найден", "Aucun texte trouvé", "Kein Text gefunden", "No se encontró texto", "Nie znaleziono tekstu");
            A("Текст скопійовано", "Text copied", "Текст скопирован", "Texte copié", "Text kopiert", "Texto copiado", "Tekst skopiowany");
            A("У Windows немає мовного пакета для розпізнавання тексту", "Windows has no language pack for text recognition", "В Windows нет языкового пакета для распознавания текста", "Windows n'a pas de module linguistique pour la reconnaissance de texte", "Windows hat kein Sprachpaket für die Texterkennung", "Windows no tiene un paquete de idioma para reconocer texto", "Windows nie ma pakietu językowego do rozpoznawania tekstu");
            A("Пошук і команди", "Search and commands", "Поиск и команды", "Recherche et commandes", "Suche und Befehle", "Búsqueda y comandos", "Wyszukiwanie i polecenia");
            A("Програми, калькулятор, таймер", "Apps, calculator, timer", "Программы, калькулятор, таймер", "Applis, calculatrice, minuteur", "Apps, Rechner, Timer", "Apps, calculadora, temporizador", "Aplikacje, kalkulator, minutnik");
            A("Чат із ШІ", "AI chat", "Чат с ИИ", "Chat IA", "KI-Chat", "Chat con IA", "Czat z AI");
            A("Острів відкривається на вкладці «Чат», курсор одразу в полі введення", "The island opens on the Chat tab with the cursor in the input box", "Остров открывается на вкладке «Чат», курсор сразу в поле ввода", "L'île s'ouvre sur l'onglet Chat, curseur dans le champ de saisie", "Die Insel öffnet den Chat-Tab, der Cursor steht im Eingabefeld", "La isla se abre en la pestaña Chat con el cursor en el campo de texto", "Wyspa otwiera kartę Czat z kursorem w polu wpisywania");
            A("Голос у текст", "Voice to text", "Голос в текст", "Voix en texte", "Sprache zu Text", "Voz a texto", "Głos na tekst");
            A("Вмикає голосове введення Windows там, де стоїть курсор. Говоріть — текст з'являється сам", "Starts Windows voice typing where the cursor is. Speak and the text appears", "Включает голосовой ввод Windows там, где стоит курсор. Говорите — текст появится сам", "Lance la saisie vocale de Windows là où se trouve le curseur. Parlez, le texte s'affiche", "Startet die Windows-Spracheingabe an der Cursorposition. Sprechen Sie, der Text erscheint", "Activa el dictado de Windows donde está el cursor. Habla y el texto aparece", "Włącza pisanie głosowe Windows tam, gdzie jest kursor. Mów, a tekst pojawi się sam");
            A("Запис у «Ножицях» Windows", "Recording in the Windows Snipping Tool", "Запись в «Ножницах» Windows", "Enregistrement dans l'Outil Capture de Windows", "Aufnahme mit dem Windows-Snipping-Tool", "Grabación con Recortes de Windows", "Nagrywanie w Narzędziu Wycinanie Windows");
            A("Знімок області", "Area screenshot", "Скриншот области", "Capture d'une zone", "Bereichsscreenshot", "Captura de un área", "Zrzut obszaru");
            A("Можна одразу малювати на знімку", "You can draw on it right away", "Можно сразу рисовать на скриншоте", "Vous pouvez dessiner dessus tout de suite", "Sie können sofort darauf zeichnen", "Puedes dibujar en ella al instante", "Od razu możesz na nim rysować");
            A("Знімок усього екрана", "Full-screen screenshot", "Скриншот всего экрана", "Capture de tout l'écran", "Screenshot des ganzen Bildschirms", "Captura de toda la pantalla", "Zrzut całego ekranu");
            A("Текст з екрана (OCR)", "Text from screen (OCR)", "Текст с экрана (OCR)", "Texte de l'écran (OCR)", "Text vom Bildschirm (OCR)", "Texto de la pantalla (OCR)", "Tekst z ekranu (OCR)");
            A("Виділіть область — текст з неї опиниться в буфері обміну", "Select an area and its text goes to the clipboard", "Выделите область — текст из неё окажется в буфере обмена", "Sélectionnez une zone, son texte ira dans le presse-papiers", "Bereich auswählen, sein Text landet in der Zwischenablage", "Selecciona un área y su texto irá al portapapeles", "Zaznacz obszar, a jego tekst trafi do schowka");
            A("Історія буфера", "Clipboard history", "История буфера", "Historique du presse-papiers", "Zwischenablage-Verlauf", "Historial del portapapeles", "Historia schowka");
            A("Вставити без форматування", "Paste as plain text", "Вставить без форматирования", "Coller sans mise en forme", "Ohne Formatierung einfügen", "Pegar sin formato", "Wklej bez formatowania");
            A("Текст з Word чи сайту без шрифтів і кольорів", "Text from Word or a website without fonts and colors", "Текст из Word или с сайта без шрифтов и цветов", "Texte de Word ou d'un site sans polices ni couleurs", "Text aus Word oder Webseiten ohne Schriften und Farben", "Texto de Word o de una web sin fuentes ni colores", "Tekst z Worda lub strony bez czcionek i kolorów");
            A("Мікрофон: вимкнути / увімкнути", "Microphone: mute / unmute", "Микрофон: выключить / включить", "Micro : couper / activer", "Mikrofon: stumm / an", "Micrófono: silenciar / activar", "Mikrofon: wycisz / włącz");
            A("Піпетка", "Color picker", "Пипетка", "Pipette", "Farbpipette", "Cuentagotas", "Pipeta");
            A("Колір будь-якої точки екрана — у буфер обміну", "Copies the color of any point on screen", "Цвет любой точки экрана — в буфер обмена", "Copie la couleur de n'importe quel point de l'écran", "Kopiert die Farbe eines beliebigen Bildschirmpunkts", "Copia el color de cualquier punto de la pantalla", "Kopiuje kolor dowolnego punktu ekranu");
            A("Відкрити чи закрити панель", "Open or close the panel", "Открыть или закрыть панель", "Ouvrir ou fermer le panneau", "Bereich öffnen oder schließen", "Abrir o cerrar el panel", "Otwórz lub zamknij panel");
            A("Наступна тема", "Next theme", "Следующая тема", "Thème suivant", "Nächstes Design", "Siguiente tema", "Następny motyw");
            A("Сховати чи показати острів", "Hide or show the island", "Скрыть или показать остров", "Masquer ou afficher l'île", "Insel aus- oder einblenden", "Ocultar o mostrar la isla", "Ukryj lub pokaż wyspę");
            A("Claude не відповів на цей запит. Спробуйте сформулювати інакше.", "Claude declined this request. Try rephrasing it.", "Claude не ответил на этот запрос. Попробуйте сформулировать иначе.", "Claude n'a pas répondu à cette demande. Essayez de la reformuler.", "Claude hat diese Anfrage abgelehnt. Formulieren Sie sie anders.", "Claude no respondió a esta solicitud. Prueba a reformularla.", "Claude nie odpowiedział na to zapytanie. Spróbuj sformułować je inaczej.");
            A("Немає з'єднання з інтернетом", "No internet connection", "Нет подключения к интернету", "Pas de connexion Internet", "Keine Internetverbindung", "Sin conexión a Internet", "Brak połączenia z internetem");
            A("Сервіс ШІ не відповідає. Спробуйте ще раз.", "The AI service isn't responding. Try again.", "Сервис ИИ не отвечает. Попробуйте ещё раз.", "Le service IA ne répond pas. Réessayez.", "Der KI-Dienst antwortet nicht. Versuchen Sie es erneut.", "El servicio de IA no responde. Inténtalo de nuevo.", "Usługa AI nie odpowiada. Spróbuj ponownie.");
            A("Ключ не підходить. Перевірте його в налаштуваннях чату.", "The key doesn't work. Check it in the chat settings.", "Ключ не подходит. Проверьте его в настройках чата.", "La clé ne fonctionne pas. Vérifiez-la dans les réglages du chat.", "Der Schlüssel funktioniert nicht. Prüfen Sie ihn in den Chat-Einstellungen.", "La clave no funciona. Revísala en los ajustes del chat.", "Klucz nie działa. Sprawdź go w ustawieniach czatu.");
            A("Забагато запитів або скінчився ліміт. Спробуйте пізніше.", "Too many requests or the limit is used up. Try later.", "Слишком много запросов или закончился лимит. Попробуйте позже.", "Trop de requêtes ou limite atteinte. Réessayez plus tard.", "Zu viele Anfragen oder Limit erreicht. Später erneut versuchen.", "Demasiadas solicitudes o límite agotado. Inténtalo más tarde.", "Za dużo zapytań lub wyczerpany limit. Spróbuj później.");
            A("Модель не знайдено. Перевірте назву моделі в налаштуваннях чату.", "Model not found. Check the model name in the chat settings.", "Модель не найдена. Проверьте название модели в настройках чата.", "Modèle introuvable. Vérifiez son nom dans les réglages du chat.", "Modell nicht gefunden. Prüfen Sie den Modellnamen in den Chat-Einstellungen.", "Modelo no encontrado. Revisa su nombre en los ajustes del chat.", "Nie znaleziono modelu. Sprawdź nazwę modelu w ustawieniach czatu.");
            A("Помилка", "Error", "Ошибка", "Erreur", "Fehler", "Error", "Błąd");
            A("Вставте ключ сюди", "Paste the key here", "Вставьте ключ сюда", "Collez la clé ici", "Schlüssel hier einfügen", "Pega la clave aquí", "Wklej klucz tutaj");
            A("Порожня відповідь. Спробуйте ще раз.", "Empty answer. Try again.", "Пустой ответ. Попробуйте ещё раз.", "Réponse vide. Réessayez.", "Leere Antwort. Versuchen Sie es erneut.", "Respuesta vacía. Inténtalo de nuevo.", "Pusta odpowiedź. Spróbuj ponownie.");
            A("Нова розмова", "New chat", "Новый разговор", "Nouvelle conversation", "Neuer Chat", "Nueva conversación", "Nowa rozmowa");
            A("Напишіть повідомлення…", "Type a message…", "Напишите сообщение…", "Écrivez un message…", "Nachricht eingeben…", "Escribe un mensaje…", "Napisz wiadomość…");
            A("Спершу додайте ключ ШІ", "Add an AI key first", "Сначала добавьте ключ ИИ", "Ajoutez d'abord une clé IA", "Fügen Sie zuerst einen KI-Schlüssel hinzu", "Primero añade una clave de IA", "Najpierw dodaj klucz AI");
            A("Спитайте що завгодно", "Ask anything", "Спросите что угодно", "Demandez ce que vous voulez", "Fragen Sie alles", "Pregunta lo que quieras", "Zapytaj o cokolwiek");
            A("пам'ятає всю розмову", "remembers the whole conversation", "помнит весь разговор", "se souvient de toute la conversation", "merkt sich das ganze Gespräch", "recuerda toda la conversación", "pamięta całą rozmowę");
            A("новий рядок", "new line", "новая строка", "nouvelle ligne", "neue Zeile", "nueva línea", "nowa linia");
            A("Додайте ключ ШІ: для Gemini і Groq він безкоштовний. Ключ зберігається тільки на цьому комп'ютері.", "Add an AI key: it's free for Gemini and Groq. The key stays on this computer only.", "Добавьте ключ ИИ: для Gemini и Groq он бесплатный. Ключ хранится только на этом компьютере.", "Ajoutez une clé IA : elle est gratuite pour Gemini et Groq. La clé reste sur cet ordinateur.", "Fügen Sie einen KI-Schlüssel hinzu: für Gemini und Groq kostenlos. Er bleibt nur auf diesem Computer.", "Añade una clave de IA: es gratis para Gemini y Groq. La clave solo se guarda en este equipo.", "Dodaj klucz AI: dla Gemini i Groq jest darmowy. Klucz zostaje tylko na tym komputerze.");
            A("Додати ключ", "Add key", "Добавить ключ", "Ajouter une clé", "Schlüssel hinzufügen", "Añadir clave", "Dodaj klucz");
            A("Ключ для чату", "Chat key", "Ключ для чата", "Clé du chat", "Chat-Schlüssel", "Clave del chat", "Klucz do czatu");
            A("Безкоштовний ключ: достатньо увійти в акаунт на сайті.", "Free key: just sign in on the website.", "Бесплатный ключ: достаточно войти в аккаунт на сайте.", "Clé gratuite : il suffit de se connecter sur le site.", "Kostenloser Schlüssel: einfach auf der Website anmelden.", "Clave gratuita: basta con iniciar sesión en la web.", "Darmowy klucz: wystarczy zalogować się na stronie.");
            A("Платний сервіс: оплата за використання на сайті сервісу.", "Paid service: you pay for usage on the service's website.", "Платный сервис: оплата за использование на сайте сервиса.", "Service payant : paiement à l'usage sur le site du service.", "Kostenpflichtig: Abrechnung nach Nutzung auf der Website des Dienstes.", "Servicio de pago: pagas por uso en la web del servicio.", "Usługa płatna: opłata za użycie na stronie usługi.");
            A("Ключ API", "API key", "Ключ API", "Clé API", "API-Schlüssel", "Clave API", "Klucz API");
            A("Отримати ключ", "Get a key", "Получить ключ", "Obtenir une clé", "Schlüssel holen", "Obtener clave", "Uzyskaj klucz");
            A("Модель (можна не міняти)", "Model (optional)", "Модель (можно не менять)", "Modèle (facultatif)", "Modell (optional)", "Modelo (opcional)", "Model (opcjonalnie)");
            A("Видалити ключ", "Remove key", "Удалить ключ", "Supprimer la clé", "Schlüssel entfernen", "Eliminar clave", "Usuń klucz");
            A("Ключ зберігається тільки на цьому комп'ютері, зашифрований для вашого облікового запису Windows. Повідомлення йдуть напряму до вибраного сервісу.", "The key is stored only on this computer, encrypted for your Windows account. Messages go straight to the chosen service.", "Ключ хранится только на этом компьютере, зашифрованный для вашей учётной записи Windows. Сообщения идут напрямую в выбранный сервис.", "La clé est stockée uniquement sur cet ordinateur, chiffrée pour votre compte Windows. Les messages vont directement au service choisi.", "Der Schlüssel liegt nur auf diesem Computer, verschlüsselt für Ihr Windows-Konto. Nachrichten gehen direkt an den gewählten Dienst.", "La clave solo se guarda en este equipo, cifrada para tu cuenta de Windows. Los mensajes van directamente al servicio elegido.", "Klucz jest przechowywany tylko na tym komputerze, zaszyfrowany dla Twojego konta Windows. Wiadomości trafiają prosto do wybranej usługi.");
            A("Чат", "Chat", "Чат", "Chat", "Chat", "Chat", "Czat");
            A("МБ", "MB", "МБ", "Mo", "MB", "MB", "MB");
            A("Завантажено", "Downloaded", "Загружено", "Téléchargé", "Heruntergeladen", "Descargado", "Pobrano");
            A("З телефона", "From phone", "С телефона", "Depuis le téléphone", "Vom Handy", "Desde el móvil", "Z telefonu");
            A("КБ", "KB", "КБ", "Ko", "KB", "KB", "KB");
            A("Налаштування…", "Settings…", "Настройки…", "Réglages…", "Einstellungen…", "Ajustes…", "Ustawienia…");
            A("Комп'ютер не підключений до мережі Wi‑Fi чи кабелем", "The computer isn't connected to Wi‑Fi or a cable network", "Компьютер не подключён к сети Wi‑Fi или кабелем", "L'ordinateur n'est connecté ni au Wi‑Fi ni par câble", "Der Computer ist weder per WLAN noch per Kabel verbunden", "El equipo no está conectado a Wi‑Fi ni por cable", "Komputer nie jest podłączony do Wi‑Fi ani kablem");
            A("Крапля", "Kraplia", "Крапля", "Kraplia", "Kraplia", "Kraplia", "Kraplia");
            A("Надіслано на комп'ютер. Знайдете на «Полиці» острова.", "Sent to the computer. You'll find it on the island's Shelf.", "Отправлено на компьютер. Найдёте на «Полке» острова.", "Envoyé à l'ordinateur. Retrouvez-le sur l'Étagère de l'île.", "An den Computer gesendet. Sie finden es im Regal der Insel.", "Enviado al equipo. Lo encontrarás en la Estantería de la isla.", "Wysłano na komputer. Znajdziesz to na Półce wyspy.");
            A("Вибрати фото чи файли", "Choose photos or files", "Выбрать фото или файлы", "Choisir des photos ou des fichiers", "Fotos oder Dateien wählen", "Elegir fotos o archivos", "Wybierz zdjęcia lub pliki");
            A("Або текст — він одразу стане в буфер обміну комп'ютера", "Or text: it goes straight to the computer's clipboard", "Или текст — он сразу попадёт в буфер обмена компьютера", "Ou du texte : il ira directement dans le presse-papiers de l'ordinateur", "Oder Text: er landet direkt in der Zwischenablage des Computers", "O texto: irá directo al portapapeles del equipo", "Albo tekst: trafi od razu do schowka komputera");
            A("Надіслати на комп'ютер", "Send to computer", "Отправить на компьютер", "Envoyer à l'ordinateur", "An Computer senden", "Enviar al equipo", "Wyślij na komputer");
            A("Полиця на комп'ютері", "Shelf on the computer", "Полка на компьютере", "Étagère de l'ordinateur", "Regal auf dem Computer", "Estantería del equipo", "Półka na komputerze");
            A("Торкніться, щоб завантажити на телефон", "Tap to download to your phone", "Нажмите, чтобы скачать на телефон", "Touchez pour télécharger sur le téléphone", "Tippen zum Herunterladen aufs Handy", "Toca para descargar en el móvil", "Dotknij, aby pobrać na telefon");
            A("Крапля — налаштування", "Kraplia settings", "Крапля — настройки", "Kraplia — réglages", "Kraplia – Einstellungen", "Kraplia: ajustes", "Kraplia — ustawienia");
            A("Версія", "Version", "Версия", "Version", "Version", "Versión", "Wersja");
            A("Зміни зберігаються одразу", "Changes are saved instantly", "Изменения сохраняются сразу", "Les changements sont enregistrés aussitôt", "Änderungen werden sofort gespeichert", "Los cambios se guardan al instante", "Zmiany zapisują się od razu");
            A("Вийти з Краплі", "Quit Kraplia", "Выйти из Крапли", "Quitter Kraplia", "Kraplia beenden", "Salir de Kraplia", "Zamknij Kraplię");
            A("Згорнутий острів", "Collapsed island", "Свёрнутый остров", "Île réduite", "Eingeklappte Insel", "Isla contraída", "Zwinięta wyspa");
            A("немає", "none", "нет", "aucun", "keine", "ninguno", "brak");
            A("Загальне", "General", "Общие", "Général", "Allgemein", "General", "Ogólne");
            A("Мова всього інтерфейсу Краплі", "Language of the whole Kraplia interface", "Язык всего интерфейса Крапли", "Langue de toute l'interface de Kraplia", "Sprache der gesamten Kraplia-Oberfläche", "Idioma de toda la interfaz de Kraplia", "Język całego interfejsu Kraplii");
            A("Ховати в повноекранних програмах", "Hide in full-screen apps", "Скрывать в полноэкранных программах", "Masquer dans les applis plein écran", "In Vollbild-Apps ausblenden", "Ocultar en apps a pantalla completa", "Ukrywaj w aplikacjach pełnoekranowych");
            A("Фільми, презентації й програми на весь екран. В іграх острів показує FPS, якщо ввімкнено ігровий режим.", "Movies, presentations and full-screen apps. In games the island shows FPS if game mode is on.", "Фильмы, презентации и программы на весь экран. В играх остров показывает FPS, если включён игровой режим.", "Films, présentations et applis plein écran. En jeu, l'île affiche les FPS si le mode jeu est activé.", "Filme, Präsentationen und Vollbild-Apps. In Spielen zeigt die Insel FPS, wenn der Spielmodus an ist.", "Películas, presentaciones y apps a pantalla completa. En juegos la isla muestra FPS si el modo juego está activado.", "Filmy, prezentacje i aplikacje pełnoekranowe. W grach wyspa pokazuje FPS, jeśli tryb gry jest włączony.");
            A("Відкривати кліком, а не наведенням", "Open on click, not on hover", "Открывать кликом, а не наведением", "Ouvrir au clic, pas au survol", "Per Klick statt beim Überfahren öffnen", "Abrir con clic, no al pasar el cursor", "Otwieraj kliknięciem, nie najechaniem");
            A("Острів не розгортатиметься, коли курсор просто проходить повз", "The island won't expand when the cursor just passes by", "Остров не будет разворачиваться, когда курсор просто проходит мимо", "L'île ne s'ouvrira pas quand le curseur passe simplement", "Die Insel klappt nicht auf, wenn der Cursor nur vorbeifährt", "La isla no se abrirá cuando el cursor solo pase por encima", "Wyspa nie rozwinie się, gdy kursor tylko przejdzie obok");
            A("Острів трохи витягується, як крапля, коли курсор поруч", "The island stretches a little, like a drop, when the cursor is near", "Остров немного вытягивается, как капля, когда курсор рядом", "L'île s'étire un peu, comme une goutte, quand le curseur est proche", "Die Insel dehnt sich wie ein Tropfen, wenn der Cursor nah ist", "La isla se estira un poco, como una gota, cuando el cursor está cerca", "Wyspa lekko się wydłuża jak kropla, gdy kursor jest blisko");
            A("Очі в пілюлі стежать за курсором і кліпають", "Eyes in the pill follow the cursor and blink", "Глаза в пилюле следят за курсором и моргают", "Les yeux de la pilule suivent le curseur et clignent", "Augen in der Pille folgen dem Cursor und blinzeln", "Los ojos de la píldora siguen el cursor y parpadean", "Oczy w pigułce śledzą kursor i mrugają");
            A("Секунди в годиннику", "Seconds on the clock", "Секунды в часах", "Secondes sur l'horloge", "Sekunden in der Uhr", "Segundos en el reloj", "Sekundy w zegarze");
            A("Ctrl + Alt + T перемикає теми по колу", "Ctrl + Alt + T cycles through themes", "Ctrl + Alt + T переключает темы по кругу", "Ctrl + Alt + T fait défiler les thèmes", "Ctrl + Alt + T wechselt die Designs", "Ctrl + Alt + T alterna los temas", "Ctrl + Alt + T przełącza motywy po kolei");
            A("Розмір", "Size", "Размер", "Taille", "Größe", "Tamaño", "Rozmiar");
            A("Прозорість", "Opacity", "Прозрачность", "Opacité", "Deckkraft", "Opacidad", "Przezroczystość");
            A("Острів прилягає до верхнього краю екрана", "The island sits flush with the top edge of the screen", "Остров прилегает к верхнему краю экрана", "L'île colle au bord supérieur de l'écran", "Die Insel liegt am oberen Bildschirmrand an", "La isla se pega al borde superior de la pantalla", "Wyspa przylega do górnej krawędzi ekranu");
            A("Навантаження системи й годинник прямо на робочому столі", "System load and a clock right on the desktop", "Загрузка системы и часы прямо на рабочем столе", "Charge système et horloge directement sur le bureau", "Systemauslastung und Uhr direkt auf dem Desktop", "Carga del sistema y reloj en el escritorio", "Obciążenie systemu i zegar na pulpicie");
            A("Блоки головної", "Home blocks", "Блоки главной", "Blocs de l'accueil", "Startseiten-Blöcke", "Bloques de inicio", "Bloki strony głównej");
            A("Музика, програми, знімки, гучність, показники — що показувати і в якому порядку", "Music, apps, screenshots, volume, stats: what to show and in what order", "Музыка, программы, скриншоты, громкость, показатели — что показывать и в каком порядке", "Musique, applis, captures, volume, stats : quoi afficher et dans quel ordre", "Musik, Apps, Screenshots, Lautstärke, Werte: was in welcher Reihenfolge erscheint", "Música, apps, capturas, volumen, datos: qué mostrar y en qué orden", "Muzyka, aplikacje, zrzuty, głośność, wskaźniki: co pokazywać i w jakiej kolejności");
            A("Налаштувати", "Customize", "Настроить", "Personnaliser", "Anpassen", "Personalizar", "Dostosuj");
            A("Правий клік по значку на головній переставляє чи прибирає програму", "Right-click an icon on Home to move or remove the app", "Правый клик по значку на главной переставляет или убирает программу", "Clic droit sur une icône de l'accueil pour déplacer ou retirer l'appli", "Rechtsklick auf ein Symbol der Startseite verschiebt oder entfernt die App", "Clic derecho en un icono de inicio para mover o quitar la app", "Prawy klik na ikonie na stronie głównej przesuwa lub usuwa aplikację");
            A("Знімок екрана з малюванням", "Screenshot with drawing", "Скриншот с рисованием", "Capture avec dessin", "Screenshot mit Zeichnen", "Captura con dibujo", "Zrzut ekranu z rysowaniem");
            A("Зробити знімок", "Take a screenshot", "Сделать скриншот", "Faire une capture", "Screenshot machen", "Hacer captura", "Zrób zrzut");
            A("Свята", "Holidays", "Праздники", "Fêtes", "Feiertage", "Fiestas", "Święta");
            A("Новорічний режим", "New Year mode", "Новогодний режим", "Mode Nouvel An", "Neujahrsmodus", "Modo Año Nuevo", "Tryb noworoczny");
            A("З острова падає сніг і накопичується на ньому зверху, а знизу висить гірлянда, що блимає в такт музиці. «Авто» — з 15 грудня до 15 січня.", "Snow falls from the island and piles up on top, and a garland below blinks to the music. \"Auto\" means December 15 to January 15.", "С острова падает снег и копится на нём сверху, а снизу висит гирлянда, мигающая в такт музыке. «Авто» — с 15 декабря по 15 января.", "La neige tombe de l'île et s'accumule dessus, une guirlande en dessous clignote au rythme de la musique. « Auto » : du 15 décembre au 15 janvier.", "Schnee fällt von der Insel und sammelt sich oben, unten blinkt eine Lichterkette zur Musik. „Auto“: 15. Dezember bis 15. Januar.", "La nieve cae de la isla y se acumula encima, y abajo una guirnalda parpadea con la música. «Auto»: del 15 de diciembre al 15 de enero.", "Z wyspy pada śnieg i zbiera się na niej, a pod spodem girlanda mruga w rytm muzyki. „Auto”: od 15 grudnia do 15 stycznia.");
            A("Клавіші", "Shortcuts", "Клавиши", "Raccourcis", "Tastenkürzel", "Atajos", "Skróty");
            A("Ці клавіші зайняті іншою програмою — оберіть інші", "These keys are taken by another app. Choose others", "Эти клавиши заняты другой программой — выберите другие", "Ces touches sont prises par une autre appli. Choisissez-en d'autres", "Diese Tasten belegt eine andere App. Wählen Sie andere", "Estas teclas las usa otra app. Elige otras", "Te klawisze zajmuje inna aplikacja. Wybierz inne");
            A("Як змінити", "How to change", "Как изменить", "Comment modifier", "So ändern", "Cómo cambiar", "Jak zmienić");
            A("Натисніть на клавіші праворуч і введіть нову комбінацію. Червона рамка — комбінацію вже забрала інша програма.", "Click the keys on the right and press a new combination. A red frame means another app already took it.", "Нажмите на клавиши справа и введите новую комбинацию. Красная рамка — комбинацию уже заняла другая программа.", "Cliquez sur les touches à droite et tapez une nouvelle combinaison. Un cadre rouge signifie qu'une autre appli l'utilise déjà.", "Klicken Sie rechts auf die Tasten und drücken Sie eine neue Kombination. Ein roter Rahmen heißt, eine andere App nutzt sie schon.", "Haz clic en las teclas de la derecha y pulsa una nueva combinación. Un marco rojo indica que otra app ya la usa.", "Kliknij klawisze po prawej i wciśnij nową kombinację. Czerwona ramka oznacza, że zajęła ją już inna aplikacja.");
            A("Чат прямо в острові", "Chat right in the island", "Чат прямо в острове", "Chat directement dans l'île", "Chat direkt in der Insel", "Chat dentro de la isla", "Czat prosto w wyspie");
            A("Вкладка «ШІ» → «Чат». Додайте свій ключ API: для Gemini і Groq він безкоштовний. Ключ зберігається тільки на цьому комп'ютері, зашифрований.", "AI tab → Chat. Add your API key: it's free for Gemini and Groq. The key is stored only on this computer, encrypted.", "Вкладка «ИИ» → «Чат». Добавьте свой ключ API: для Gemini и Groq он бесплатный. Ключ хранится только на этом компьютере, зашифрованным.", "Onglet IA → Chat. Ajoutez votre clé API : gratuite pour Gemini et Groq. La clé reste chiffrée sur cet ordinateur.", "KI-Tab → Chat. Fügen Sie Ihren API-Schlüssel hinzu: für Gemini und Groq kostenlos. Er bleibt verschlüsselt auf diesem Computer.", "Pestaña IA → Chat. Añade tu clave API: es gratis para Gemini y Groq. Se guarda cifrada solo en este equipo.", "Karta AI → Czat. Dodaj swój klucz API: dla Gemini i Groq jest darmowy. Klucz zostaje zaszyfrowany tylko na tym komputerze.");
            A("ключ додано", "key added", "ключ добавлен", "clé ajoutée", "Schlüssel hinzugefügt", "clave añadida", "klucz dodany");
            A("безкоштовний ключ", "free key", "бесплатный ключ", "clé gratuite", "kostenloser Schlüssel", "clave gratuita", "darmowy klucz");
            A("платний ключ", "paid key", "платный ключ", "clé payante", "kostenpflichtiger Schlüssel", "clave de pago", "płatny klucz");
            A("Змінити ключ", "Change key", "Изменить ключ", "Changer la clé", "Schlüssel ändern", "Cambiar clave", "Zmień klucz");
            A("Що відкривати на вкладці «ШІ»", "What the AI tab opens", "Что открывать на вкладке «ИИ»", "Ce qu'ouvre l'onglet IA", "Was der KI-Tab öffnet", "Qué abre la pestaña IA", "Co otwiera karta AI");
            A("Острів скаже, коли Claude Code чекає на вас або закінчив роботу", "The island tells you when Claude Code is waiting for you or has finished", "Остров скажет, когда Claude Code ждёт вас или закончил работу", "L'île vous prévient quand Claude Code vous attend ou a terminé", "Die Insel meldet, wenn Claude Code auf Sie wartet oder fertig ist", "La isla te avisa cuando Claude Code te espera o ha terminado", "Wyspa powie, gdy Claude Code czeka na Ciebie lub skończył pracę");
            A("Місто", "City", "Город", "Ville", "Stadt", "Ciudad", "Miasto");
            A("Погода й схід/захід сонця для цього міста", "Weather and sunrise/sunset for this city", "Погода и восход/закат для этого города", "Météo et lever/coucher du soleil pour cette ville", "Wetter und Sonnenauf-/untergang für diese Stadt", "Tiempo y salida/puesta de sol de esta ciudad", "Pogoda i wschód/zachód słońca dla tego miasta");
            A("Назва міста", "City name", "Название города", "Nom de la ville", "Stadtname", "Nombre de la ciudad", "Nazwa miasta");
            A("Текст пісні", "Lyrics", "Текст песни", "Paroles", "Liedtext", "Letra", "Tekst piosenki");
            A("Завантажувати синхронний текст для пісні, що грає", "Load synced lyrics for the song that's playing", "Загружать синхронный текст для играющей песни", "Charger les paroles synchronisées du morceau en cours", "Synchronisierte Liedtexte für den laufenden Song laden", "Cargar la letra sincronizada de la canción que suena", "Pobieraj zsynchronizowany tekst odtwarzanej piosenki");
            A("Ігри", "Games", "Игры", "Jeux", "Spiele", "Juegos", "Gry");
            A("Ігровий режим", "Game mode", "Игровой режим", "Mode jeu", "Spielmodus", "Modo juego", "Tryb gry");
            A("У грі острів показує FPS, навантаження процесора, відеокарти й пам'яті", "In games the island shows FPS and CPU, GPU and RAM load", "В игре остров показывает FPS, загрузку процессора, видеокарты и памяти", "En jeu, l'île affiche les FPS et la charge CPU, GPU et RAM", "Im Spiel zeigt die Insel FPS sowie CPU-, GPU- und RAM-Last", "En juegos la isla muestra FPS y la carga de CPU, GPU y RAM", "W grach wyspa pokazuje FPS oraz obciążenie CPU, GPU i RAM");
            A("Щоб рахувати кадри, Крапля має працювати від адміністратора", "To count frames, Kraplia must run as administrator", "Чтобы считать кадры, Крапля должна работать от администратора", "Pour compter les images, Kraplia doit tourner en administrateur", "Zum Zählen der Bilder muss Kraplia als Administrator laufen", "Para contar fotogramas, Kraplia debe ejecutarse como administrador", "Aby liczyć klatki, Kraplia musi działać jako administrator");
            A("Увімкнено: Крапля працює від адміністратора", "On: Kraplia runs as administrator", "Включено: Крапля работает от администратора", "Activé : Kraplia tourne en administrateur", "An: Kraplia läuft als Administrator", "Activado: Kraplia se ejecuta como administrador", "Włączone: Kraplia działa jako administrator");
            A("Полиця", "Shelf", "Полка", "Étagère", "Regal", "Estantería", "Półka");
            A("Показувати нові завантаження", "Show new downloads", "Показывать новые загрузки", "Afficher les nouveaux téléchargements", "Neue Downloads anzeigen", "Mostrar nuevas descargas", "Pokazuj nowe pobrania");
            A("Коли файл завантажився, острів покаже його назву й розмір, а файл ляже на полицю", "When a file finishes downloading, the island shows its name and size and puts it on the shelf", "Когда файл загрузился, остров покажет его название и размер, а файл ляжет на полку", "Quand un fichier est téléchargé, l'île affiche son nom et sa taille et le pose sur l'étagère", "Ist eine Datei heruntergeladen, zeigt die Insel Name und Größe und legt sie ins Regal", "Cuando termina una descarga, la isla muestra su nombre y tamaño y la pone en la estantería", "Gdy plik się pobierze, wyspa pokaże jego nazwę i rozmiar, a plik trafi na półkę");
            A("Файли з телефона", "Files from your phone", "Файлы с телефона", "Fichiers du téléphone", "Dateien vom Handy", "Archivos del móvil", "Pliki z telefonu");
            A("Зберігаються в «Завантаження\\Kraplia»", "Saved to Downloads\\Kraplia", "Сохраняются в «Загрузки\\Kraplia»", "Enregistrés dans Téléchargements\\Kraplia", "Gespeichert unter Downloads\\Kraplia", "Se guardan en Descargas\\Kraplia", "Zapisywane w Pobrane\\Kraplia");
            A("Відкрити папку", "Open folder", "Открыть папку", "Ouvrir le dossier", "Ordner öffnen", "Abrir carpeta", "Otwórz folder");
            A("Очистити полицю", "Clear the shelf", "Очистить полку", "Vider l'étagère", "Regal leeren", "Vaciar la estantería", "Wyczyść półkę");
            A("Файли залишаться на місці, зникнуть лише з полиці", "Files stay where they are, they just leave the shelf", "Файлы останутся на месте, исчезнут только с полки", "Les fichiers restent en place, ils quittent seulement l'étagère", "Die Dateien bleiben, sie verschwinden nur aus dem Regal", "Los archivos se quedan donde están, solo salen de la estantería", "Pliki zostaną na miejscu, znikną tylko z półki");
            A("Про програму", "About", "О программе", "À propos", "Info", "Acerca de", "O programie");
            A("Острів у стилі Dynamic Island для Windows і Linux", "A Dynamic Island-style island for Windows and Linux", "Остров в стиле Dynamic Island для Windows и Linux", "Une île façon Dynamic Island pour Windows et Linux", "Eine Insel im Stil von Dynamic Island für Windows und Linux", "Una isla al estilo Dynamic Island para Windows y Linux", "Wyspa w stylu Dynamic Island dla Windows i Linux");
            A("Малий", "Small", "Маленький", "Petit", "Klein", "Pequeño", "Mały");
            A("Звичайний", "Normal", "Обычный", "Normal", "Normal", "Normal", "Normalny");
            A("Великий", "Large", "Большой", "Grand", "Groß", "Grande", "Duży");
            A("Авто", "Auto", "Авто", "Auto", "Auto", "Auto", "Auto");
            A("Завжди", "Always", "Всегда", "Toujours", "Immer", "Siempre", "Zawsze");
            A("Вимкнено", "Off", "Выключено", "Désactivé", "Aus", "Desactivado", "Wyłączone");
            A("Б", "B", "Б", "o", "B", "B", "B");
            A("ГБ", "GB", "ГБ", "Go", "GB", "GB", "GB");
            A("На полиці", "On the shelf", "На полке", "Sur l'étagère", "Im Regal", "En la estantería", "Na półce");
            A("Полиця порожня", "The shelf is empty", "Полка пуста", "L'étagère est vide", "Das Regal ist leer", "La estantería está vacía", "Półka jest pusta");
            A("Киньте файли на острів — вони чекатимуть тут, поки ви не перетягнете їх у потрібне вікно. Сюди ж потрапляють нові завантаження.", "Drop files on the island and they'll wait here until you drag them into another window. New downloads land here too.", "Бросьте файлы на остров — они будут ждать здесь, пока вы не перетащите их в нужное окно. Сюда же попадают новые загрузки.", "Déposez des fichiers sur l'île, ils attendront ici jusqu'à ce que vous les glissiez dans une fenêtre. Les nouveaux téléchargements arrivent aussi ici.", "Ziehen Sie Dateien auf die Insel, sie warten hier, bis Sie sie in ein Fenster ziehen. Neue Downloads landen auch hier.", "Suelta archivos en la isla y esperarán aquí hasta que los arrastres a otra ventana. Las nuevas descargas también llegan aquí.", "Upuść pliki na wyspę, a poczekają tu, aż przeciągniesz je do innego okna. Trafiają tu też nowe pobrania.");
            A("Папка", "Folder", "Папка", "Dossier", "Ordner", "Carpeta", "Folder");
            A("файл зник", "file is gone", "файл исчез", "fichier introuvable", "Datei fehlt", "archivo no encontrado", "plik zniknął");
            A("ще", "more", "ещё", "de plus", "weitere", "más", "więcej");
            A("Не вдалося відкрити", "Couldn't open", "Не удалось открыть", "Impossible d'ouvrir", "Öffnen fehlgeschlagen", "No se pudo abrir", "Nie udało się otworzyć");
            A("Показати в папці", "Show in folder", "Показать в папке", "Afficher dans le dossier", "Im Ordner anzeigen", "Mostrar en la carpeta", "Pokaż w folderze");
            A("вставте в будь-яке вікно", "paste into any window", "вставьте в любое окно", "collez dans n'importe quelle fenêtre", "in ein beliebiges Fenster einfügen", "pega en cualquier ventana", "wklej w dowolne okno");
            A("Прибрати з полиці", "Remove from shelf", "Убрать с полки", "Retirer de l'étagère", "Aus dem Regal entfernen", "Quitar de la estantería", "Usuń z półki");
            A("Телефон", "Phone", "Телефон", "Téléphone", "Handy", "Móvil", "Telefon");
            A("підключено", "connected", "подключено", "connecté", "verbunden", "conectado", "połączono");
            A("чекаю на телефон", "waiting for the phone", "жду телефон", "en attente du téléphone", "warte auf das Handy", "esperando el móvil", "czekam na telefon");
            A("не підключено", "not connected", "не подключено", "non connecté", "nicht verbunden", "no conectado", "nie połączono");
            A("Наведіть камеру телефона. Телефон і комп'ютер мають бути в одній мережі Wi‑Fi.", "Point your phone's camera here. The phone and computer must be on the same Wi‑Fi.", "Наведите камеру телефона. Телефон и компьютер должны быть в одной сети Wi‑Fi.", "Visez avec l'appareil photo du téléphone. Le téléphone et l'ordinateur doivent être sur le même Wi‑Fi.", "Richten Sie die Handykamera hierauf. Handy und Computer müssen im selben WLAN sein.", "Apunta con la cámara del móvil. El móvil y el equipo deben estar en la misma Wi‑Fi.", "Skieruj aparat telefonu. Telefon i komputer muszą być w tej samej sieci Wi‑Fi.");
            A("Фото, файли й текст з телефона — за QR-кодом, через домашній Wi‑Fi", "Photos, files and text from your phone via a QR code over home Wi‑Fi", "Фото, файлы и текст с телефона — по QR-коду, через домашний Wi‑Fi", "Photos, fichiers et texte du téléphone via un QR code, sur le Wi‑Fi de la maison", "Fotos, Dateien und Text vom Handy per QR-Code über das WLAN zu Hause", "Fotos, archivos y texto del móvil con un código QR por la Wi‑Fi de casa", "Zdjęcia, pliki i tekst z telefonu przez kod QR, w domowej sieci Wi‑Fi");
            A("Відключити", "Disconnect", "Отключить", "Déconnecter", "Trennen", "Desconectar", "Rozłącz");
            A("Текст з телефона скопійовано", "Text from the phone copied", "Текст с телефона скопирован", "Texte du téléphone copié", "Text vom Handy kopiert", "Texto del móvil copiado", "Skopiowano tekst z telefonu");
            A("Не вдалося підключити телефон", "Couldn't connect the phone", "Не удалось подключить телефон", "Impossible de connecter le téléphone", "Handy konnte nicht verbunden werden", "No se pudo conectar el móvil", "Nie udało się połączyć telefonu");
            A("Перевірити оновлення", "Check for updates", "Проверить обновления", "Rechercher des mises à jour", "Nach Updates suchen", "Buscar actualizaciones", "Sprawdź aktualizacje");
            A("Рухається в такт музиці", "Moves to the music", "Двигается в такт музыке", "Bouge au rythme de la musique", "Bewegt sich zur Musik", "Se mueve al ritmo de la música", "Rusza się w rytm muzyki");
            A("Коли грає музика, острів трохи «дихає» на кожен удар", "When music plays, the island gently \"breathes\" on every beat", "Когда играет музыка, остров слегка «дышит» на каждый удар", "Quand la musique joue, l'île « respire » à chaque temps", "Wenn Musik läuft, „atmet“ die Insel bei jedem Schlag", "Cuando suena música, la isla «respira» con cada golpe", "Gdy gra muzyka, wyspa lekko „oddycha” na każdy takt");
            A("Перевіряти оновлення", "Check for updates automatically", "Проверять обновления", "Rechercher les mises à jour automatiquement", "Automatisch nach Updates suchen", "Buscar actualizaciones automáticamente", "Sprawdzaj aktualizacje automatycznie");
            A("Коли вийде нова версія, з'явиться вікно: оновити одразу в програмі чи відкрити GitHub", "When a new version comes out, a window lets you update in the app or open GitHub", "Когда выйдет новая версия, появится окно: обновить прямо в программе или открыть GitHub", "Quand une nouvelle version sort, une fenêtre propose de mettre à jour dans l'appli ou d'ouvrir GitHub", "Erscheint eine neue Version, können Sie im Fenster direkt aktualisieren oder GitHub öffnen", "Cuando salga una versión nueva, una ventana te deja actualizar en la app o abrir GitHub", "Gdy wyjdzie nowa wersja, okno pozwoli zaktualizować w aplikacji lub otworzyć GitHub");
            A("Оновлення", "Updates", "Обновления", "Mises à jour", "Updates", "Actualizaciones", "Aktualizacje");
            A("Ваша версія", "Your version", "Ваша версия", "Votre version", "Ihre Version", "Tu versión", "Twoja wersja");
            A("Перевірити зараз", "Check now", "Проверить сейчас", "Vérifier maintenant", "Jetzt prüfen", "Comprobar ahora", "Sprawdź teraz");
            A("Завантажений файл пошкоджений", "The downloaded file is damaged", "Загруженный файл повреждён", "Le fichier téléchargé est endommagé", "Die heruntergeladene Datei ist beschädigt", "El archivo descargado está dañado", "Pobrany plik jest uszkodzony");
            A("Завантажено не ту версію", "The wrong version was downloaded", "Загружена не та версия", "La mauvaise version a été téléchargée", "Falsche Version heruntergeladen", "Se descargó una versión incorrecta", "Pobrano niewłaściwą wersję");
            A("Оновлення Краплі", "Kraplia update", "Обновление Крапли", "Mise à jour de Kraplia", "Kraplia-Update", "Actualización de Kraplia", "Aktualizacja Kraplii");
            A("Доступна нова версія", "New version available", "Доступна новая версия", "Nouvelle version disponible", "Neue Version verfügbar", "Nueva versión disponible", "Dostępna nowa wersja");
            A("У вас версія", "You have version", "У вас версия", "Vous avez la version", "Sie haben Version", "Tienes la versión", "Masz wersję");
            A("Що нового", "What's new", "Что нового", "Nouveautés", "Was ist neu", "Novedades", "Co nowego");
            A("Оновити зараз", "Update now", "Обновить сейчас", "Mettre à jour", "Jetzt aktualisieren", "Actualizar ahora", "Aktualizuj teraz");
            A("Відкрити GitHub", "Open GitHub", "Открыть GitHub", "Ouvrir GitHub", "GitHub öffnen", "Abrir GitHub", "Otwórz GitHub");
            A("Пізніше", "Later", "Позже", "Plus tard", "Später", "Más tarde", "Później");
            A("Пропустити цю версію", "Skip this version", "Пропустить эту версию", "Ignorer cette version", "Diese Version überspringen", "Omitir esta versión", "Pomiń tę wersję");
            A("У цьому випуску немає файлу для Windows: оновіть з GitHub", "This release has no Windows file: update from GitHub", "В этом выпуске нет файла для Windows: обновите с GitHub", "Cette version n'a pas de fichier Windows : mettez à jour depuis GitHub", "Dieses Release hat keine Windows-Datei: von GitHub aktualisieren", "Esta versión no tiene archivo para Windows: actualiza desde GitHub", "To wydanie nie ma pliku dla Windows: zaktualizuj z GitHub");
            A("Опис змін — на сторінці випуску на GitHub.", "The changes are listed on the release page on GitHub.", "Описание изменений — на странице выпуска на GitHub.", "Les changements sont sur la page de la version sur GitHub.", "Die Änderungen stehen auf der Release-Seite auf GitHub.", "Los cambios están en la página de la versión en GitHub.", "Opis zmian jest na stronie wydania na GitHub.");
            A("Немає доступу до папки програми. Завантажте нову версію з GitHub.", "No access to the app folder. Download the new version from GitHub.", "Нет доступа к папке программы. Скачайте новую версию с GitHub.", "Pas d'accès au dossier de l'appli. Téléchargez la nouvelle version sur GitHub.", "Kein Zugriff auf den Programmordner. Laden Sie die neue Version von GitHub.", "No hay acceso a la carpeta de la app. Descarga la nueva versión desde GitHub.", "Brak dostępu do folderu aplikacji. Pobierz nową wersję z GitHub.");
            A("Не вдалося оновити", "Couldn't update", "Не удалось обновить", "Échec de la mise à jour", "Aktualisierung fehlgeschlagen", "No se pudo actualizar", "Nie udało się zaktualizować");
            A("Перезапускаю Краплю…", "Restarting Kraplia…", "Перезапускаю Краплю…", "Redémarrage de Kraplia…", "Kraplia wird neu gestartet…", "Reiniciando Kraplia…", "Ponowne uruchamianie Kraplii…");
            A("Перевіряю оновлення…", "Checking for updates…", "Проверяю обновления…", "Recherche de mises à jour…", "Suche nach Updates…", "Buscando actualizaciones…", "Sprawdzam aktualizacje…");
            A("Не вдалося перевірити оновлення", "Couldn't check for updates", "Не удалось проверить обновления", "Impossible de vérifier les mises à jour", "Updates konnten nicht geprüft werden", "No se pudieron buscar actualizaciones", "Nie udało się sprawdzić aktualizacji");
            A("немає з'єднання з GitHub", "no connection to GitHub", "нет соединения с GitHub", "pas de connexion à GitHub", "keine Verbindung zu GitHub", "sin conexión con GitHub", "brak połączenia z GitHub");
            A("У вас найновіша версія", "You have the latest version", "У вас самая новая версия", "Vous avez la dernière version", "Sie haben die neueste Version", "Tienes la versión más reciente", "Masz najnowszą wersję");
            A("Новий рік: авто", "New Year: auto", "Новый год: авто", "Nouvel An : auto", "Neujahr: auto", "Año Nuevo: auto", "Nowy Rok: auto");
            A("Новий рік: завжди", "New Year: always", "Новый год: всегда", "Nouvel An : toujours", "Neujahr: immer", "Año Nuevo: siempre", "Nowy Rok: zawsze");
            A("Новий рік: вимкнено", "New Year: off", "Новый год: выключен", "Nouvel An : désactivé", "Neujahr: aus", "Año Nuevo: desactivado", "Nowy Rok: wyłączony");
            A("Сніг: завжди", "Snow: always", "Снег: всегда", "Neige : toujours", "Schnee: immer", "Nieve: siempre", "Śnieg: zawsze");
            A("Сніг: вимкнено", "Snow: off", "Снег: выключен", "Neige : désactivée", "Schnee: aus", "Nieve: desactivada", "Śnieg: wyłączony");
            A("FPS у пілюлі працює", "FPS in the pill is on", "FPS в пилюле работает", "Les FPS s'affichent dans la pilule", "FPS in der Pille aktiv", "FPS en la píldora activado", "FPS w pigułce działa");
            A("FPS: не вдалося запустити лічильник", "FPS: couldn't start the counter", "FPS: не удалось запустить счётчик", "FPS : impossible de lancer le compteur", "FPS: Zähler konnte nicht starten", "FPS: no se pudo iniciar el contador", "FPS: nie udało się uruchomić licznika");
            A("ШІ", "AI", "ИИ", "IA", "KI", "IA", "AI");
            A("Відкрити", "Open", "Открыть", "Ouvrir", "Öffnen", "Abrir", "Otwórz");
            A("Закрити", "Close", "Закрыть", "Fermer", "Schließen", "Cerrar", "Zamknij");
            A("Показати", "Show", "Показать", "Afficher", "Zeigen", "Mostrar", "Pokaż");
            A("Відкривається…", "Opening…", "Открывается…", "Ouverture…", "Wird geöffnet…", "Abriendo…", "Otwieranie…");
            A("Відкрито під островом", "Open under the island", "Открыто под островом", "Ouvert sous l'île", "Unter der Insel geöffnet", "Abierto bajo la isla", "Otwarte pod wyspą");
            A("Чат із ШІ від Anthropic", "AI chat by Anthropic", "Чат с ИИ от Anthropic", "Chat IA d'Anthropic", "KI-Chat von Anthropic", "Chat de IA de Anthropic", "Czat AI od Anthropic");
            A("Чат із ШІ від Google", "AI chat by Google", "Чат с ИИ от Google", "Chat IA de Google", "KI-Chat von Google", "Chat de IA de Google", "Czat AI od Google");
            A("Увійдіть в акаунт прямо на сайті. Крапля не бачить ваших паролів.", "Sign in right on the website. Kraplia never sees your passwords.", "Войдите в аккаунт прямо на сайте. Крапля не видит ваших паролей.", "Connectez-vous directement sur le site. Kraplia ne voit pas vos mots de passe.", "Melden Sie sich direkt auf der Website an. Kraplia sieht Ihre Passwörter nicht.", "Inicia sesión directamente en el sitio. Kraplia no ve tus contraseñas.", "Zaloguj się bezpośrednio na stronie. Kraplia nie widzi Twoich haseł.");
            A("Вікно відкривається під островом, а вхід зберігається.", "The window opens under the island, and you stay signed in.", "Окно открывается под островом, а вход сохраняется.", "La fenêtre s'ouvre sous l'île et vous restez connecté.", "Das Fenster öffnet sich unter der Insel, und Sie bleiben angemeldet.", "La ventana se abre bajo la isla y la sesión se mantiene.", "Okno otwiera się pod wyspą, a logowanie zostaje zapamiętane.");
            A("Чат прямо в острові. Увійдіть в акаунт один раз — вхід зберігається.", "Chat right in the island. Sign in once, and you stay signed in.", "Чат прямо в острове. Войдите в аккаунт один раз — вход сохраняется.", "Le chat directement dans l'île. Connectez-vous une fois, la session est gardée.", "Chat direkt in der Insel. Einmal anmelden, die Anmeldung bleibt.", "Chat dentro de la isla. Inicia sesión una vez y se mantiene.", "Czat prosto w wyspie. Zaloguj się raz, a logowanie zostanie zapamiętane.");
            A("Для чату потрібен WebView2 від Microsoft", "The chat needs Microsoft WebView2", "Для чата нужен WebView2 от Microsoft", "Le chat nécessite Microsoft WebView2", "Der Chat braucht Microsoft WebView2", "El chat necesita Microsoft WebView2", "Czat wymaga Microsoft WebView2");
            A("Його можна встановити безкоштовно або відкрити чат в окремому вікні.", "Install it for free, or open the chat in a separate window.", "Его можно установить бесплатно или открыть чат в отдельном окне.", "Installez-le gratuitement ou ouvrez le chat dans une fenêtre séparée.", "Installieren Sie es kostenlos oder öffnen Sie den Chat in einem eigenen Fenster.", "Instálalo gratis o abre el chat en una ventana aparte.", "Zainstaluj go za darmo lub otwórz czat w osobnym oknie.");
            A("Не вдалося запустити чат", "Couldn't start the chat", "Не удалось запустить чат", "Impossible de lancer le chat", "Chat konnte nicht gestartet werden", "No se pudo iniciar el chat", "Nie udało się uruchomić czatu");
            A("Завантаження…", "Loading…", "Загрузка…", "Chargement…", "Wird geladen…", "Cargando…", "Ładowanie…");
            A("Увійдіть в акаунт прямо в чаті. Крапля не бачить ваших паролів.", "Sign in right in the chat. Kraplia never sees your passwords.", "Войдите в аккаунт прямо в чате. Крапля не видит ваших паролей.", "Connectez-vous directement dans le chat. Kraplia ne voit pas vos mots de passe.", "Melden Sie sich direkt im Chat an. Kraplia sieht Ihre Passwörter nicht.", "Inicia sesión dentro del chat. Kraplia no ve tus contraseñas.", "Zaloguj się prosto w czacie. Kraplia nie widzi Twoich haseł.");
            A("Спробувати ще", "Try again", "Попробовать ещё", "Réessayer", "Erneut versuchen", "Reintentar", "Spróbuj ponownie");
            A("Встановити WebView2", "Get WebView2", "Установить WebView2", "Installer WebView2", "WebView2 holen", "Instalar WebView2", "Zainstaluj WebView2");
            A("Відкрити у вікні", "Open in a window", "Открыть в окне", "Ouvrir dans une fenêtre", "Im Fenster öffnen", "Abrir en ventana", "Otwórz w oknie");
            A("Закрити Краплю", "Quit Kraplia", "Закрыть Краплю", "Quitter Kraplia", "Kraplia beenden", "Cerrar Kraplia", "Zamknij Kraplię");
            A("Клавіші, щоб закрити Краплю", "Keys to quit Kraplia", "Клавиши, чтобы закрыть Краплю", "Touches pour quitter Kraplia", "Tasten zum Beenden von Kraplia", "Teclas para cerrar Kraplia", "Klawisze do zamknięcia Kraplii");
            A("Змінити", "Change", "Изменить", "Modifier", "Ändern", "Cambiar", "Zmień");
            A("вимкнено", "off", "выключено", "désactivé", "aus", "desactivado", "wyłączone");
            A("зайнято іншою програмою", "taken by another app", "занято другой программой", "déjà utilisé par une autre app", "von einer anderen App belegt", "usado por otra app", "zajęte przez inną aplikację");
            A("Натисніть нову комбінацію клавіш", "Press the new key combination", "Нажмите новое сочетание клавиш", "Appuyez sur la nouvelle combinaison", "Drücken Sie die neue Tastenkombination", "Pulsa la nueva combinación de teclas", "Naciśnij nową kombinację klawiszy");
            A("Потрібна клавіша Ctrl, Alt або Win", "Use Ctrl, Alt or Win with a key", "Нужна клавиша Ctrl, Alt или Win", "Utilisez Ctrl, Alt ou Win avec une touche", "Mit Strg, Alt oder Win kombinieren", "Usa Ctrl, Alt o Win con una tecla", "Użyj Ctrl, Alt lub Win z klawiszem");
            A("Ця комбінація вже є в Краплі", "Kraplia already uses this combination", "Эта комбинация уже есть в Крапле", "Kraplia utilise déjà cette combinaison", "Kraplia nutzt diese Kombination bereits", "Kraplia ya usa esta combinación", "Kraplia już używa tej kombinacji");
            A("Зберегти", "Save", "Сохранить", "Enregistrer", "Speichern", "Guardar", "Zapisz");
            A("Вимкнути", "Turn off", "Выключить", "Désactiver", "Ausschalten", "Desactivar", "Wyłącz");
            A("Скасувати", "Cancel", "Отмена", "Annuler", "Abbrechen", "Cancelar", "Anuluj");
            A("Крапля вже працює", "Kraplia is already running", "Крапля уже работает", "Kraplia est déjà lancé", "Kraplia läuft bereits", "Kraplia ya está abierta", "Kraplia już działa");
            A("FPS потребує прав адміністратора", "FPS needs administrator rights", "FPS нужны права администратора", "Les FPS exigent les droits admin", "FPS braucht Administratorrechte", "FPS requiere permisos de administrador", "FPS wymaga uprawnień administratora");
            A("Перезапустити", "Restart", "Перезапустить", "Redémarrer", "Neu starten", "Reiniciar", "Uruchom ponownie");
            A("Увімкнути FPS (перезапуск від адміністратора)", "Turn on FPS (restart as administrator)", "Включить FPS (перезапуск от администратора)", "Activer les FPS (redémarrer en admin)", "FPS einschalten (als Administrator neu starten)", "Activar FPS (reiniciar como administrador)", "Włącz FPS (uruchom ponownie jako administrator)");
            A("Файли", "Files", "Файлы", "Fichiers", "Dateien", "Archivos", "Pliki");
            A("Термінал", "Terminal", "Терминал", "Terminal", "Terminal", "Terminal", "Terminal");
            A("Налаштування", "Settings", "Настройки", "Paramètres", "Einstellungen", "Ajustes", "Ustawienia");
            A("Програму не знайдено", "App not found", "Программа не найдена", "Application introuvable", "Programm nicht gefunden", "Aplicación no encontrada", "Nie znaleziono aplikacji");
            A("Крапля — острів для Linux", "Kraplia — island for Linux", "Крапля — остров для Linux", "Kraplia — l'île pour Linux", "Kraplia — Insel für Linux", "Kraplia — isla para Linux", "Kraplia — wyspa dla Linux");
            A("Усе це можна змінити потім на вкладці «Вигляд».", "You can change all of this later in the Appearance tab.", "Всё это можно изменить потом на вкладке «Внешний вид».", "Tout cela peut être modifié plus tard dans l'onglet Apparence.", "Alles lässt sich später im Tab „Aussehen“ ändern.", "Puedes cambiarlo todo luego en la pestaña Apariencia.", "Wszystko to zmienisz później na karcie „Wygląd”.");
        }
    }
}
