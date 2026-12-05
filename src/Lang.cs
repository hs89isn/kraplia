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
            A("Файли", "Files", "Файлы", "Fichiers", "Dateien", "Archivos", "Pliki");
            A("Термінал", "Terminal", "Терминал", "Terminal", "Terminal", "Terminal", "Terminal");
            A("Налаштування", "Settings", "Настройки", "Paramètres", "Einstellungen", "Ajustes", "Ustawienia");
            A("Програму не знайдено", "App not found", "Программа не найдена", "Application introuvable", "Programm nicht gefunden", "Aplicación no encontrada", "Nie znaleziono aplikacji");
            A("Крапля — острів для Linux", "Kraplia — island for Linux", "Крапля — остров для Linux", "Kraplia — l'île pour Linux", "Kraplia — Insel für Linux", "Kraplia — isla para Linux", "Kraplia — wyspa dla Linux");
            A("Усе це можна змінити потім на вкладці «Вигляд».", "You can change all of this later in the Appearance tab.", "Всё это можно изменить потом на вкладке «Внешний вид».", "Tout cela peut être modifié plus tard dans l'onglet Apparence.", "Alles lässt sich später im Tab „Aussehen“ ändern.", "Puedes cambiarlo todo luego en la pestaña Apariencia.", "Wszystko to zmienisz później na karcie „Wygląd”.");
        }
    }
}
