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
