using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Mouse&Keyboard")]
[assembly: AssemblyProduct("Mouse&Keyboard")]
[assembly: AssemblyCompany("AliginigenaOF")]
[assembly: AssemblyVersion("1.0.0.0")]

// Mouse&Keyboard - records and plays keyboard/mouse macros while the game is focused.
// F7 = start/stop recording | F8 = start/stop playback

class MacroEvent
{
    public int Type;      // 0 = key, 1 = mouse
    public bool Down;
    public int Vk, Scan;
    public bool Ext;
    public int Btn;       // 0 left, 1 right, 2 middle
    public int X, Y;
    public double T;      // ms since first event
}

class LangItem
{
    public string Code, English, Native;
    public LangItem(string code, string english, string native)
    {
        Code = code; English = english; Native = native;
    }
    public override string ToString()
    {
        return Code == "en" ? "English" : Native + " (" + English + ")";
    }
}

class Hotkey
{
    public bool Mouse;   // false = teclado (Code = virtual-key), true = mouse (4 = botao 3/meio, 5 = botao 4, 6 = botao 5)
    public int Code;
    public Hotkey(bool mouse, int code) { Mouse = mouse; Code = code; }
    public string Id { get { return (Mouse ? "M" : "K") + Code; } }
}

class MacroForm : Form
{
    // ---------- Win32 ----------
    delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct MSLLHOOKSTRUCT { public int x, y; public uint mouseData, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)]
    struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct INPUT { public uint type; public InputUnion U; }

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")]
    static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")]
    static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")]
    static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")]
    static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")]
    static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("winmm.dll")]
    static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")]
    static extern uint timeEndPeriod(uint ms);

    const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;

    // ---------- idiomas ----------
    // Ordem das traducoes: en, pt, es, fr, de, it, ru, zh, ko
    static readonly string[] Codes = { "en", "pt", "es", "fr", "de", "it", "ru", "zh", "ko" };

    static readonly Dictionary<string, string[]> Tr = new Dictionary<string, string[]>
    {
        { "rec", new[] { "Record", "Gravar", "Grabar", "Enregistrer", "Aufnehmen", "Registra", "Запись", "录制", "녹화" } },
        { "play", new[] { "Play", "Reproduzir", "Reproducir", "Lire", "Abspielen", "Riproduci", "Воспроизвести", "播放", "재생" } },
        { "stop", new[] { "Stop", "Parar", "Detener", "Arrêter", "Stopp", "Ferma", "Стоп", "停止", "중지" } },
        { "clear", new[] { "Clear", "Limpar", "Limpiar", "Effacer", "Leeren", "Cancella", "Очистить", "清除", "지우기" } },
        { "save", new[] { "Save", "Salvar", "Guardar", "Sauvegarder", "Speichern", "Salva", "Сохранить", "保存", "저장" } },
        { "load", new[] { "Load", "Carregar", "Cargar", "Charger", "Laden", "Carica", "Загрузить", "加载", "불러오기" } },
        { "options", new[] { "Options", "Opções", "Opciones", "Options", "Optionen", "Opzioni", "Параметры", "选项", "옵션" } },
        { "mouse", new[] { "Record mouse clicks", "Gravar cliques do mouse", "Grabar clics del ratón", "Enregistrer les clics", "Mausklicks aufnehmen", "Registra i clic", "Записывать клики мыши", "录制鼠标点击", "마우스 클릭 녹화" } },
        { "loops", new[] { "Repeats (0 = infinite):", "Repetições (0 = infinito):", "Repeticiones (0 = infinito):", "Répétitions (0 = infini) :", "Wiederholungen (0 = unendlich):", "Ripetizioni (0 = infinito):", "Повторы (0 = бесконечно):", "重复次数（0 = 无限）：", "반복 횟수 (0 = 무한):" } },
        { "gap", new[] { "Pause between repeats (ms):", "Pausa entre repetições (ms):", "Pausa entre repeticiones (ms):", "Pause entre les répétitions (ms) :", "Pause zwischen Wiederholungen (ms):", "Pausa tra le ripetizioni (ms):", "Пауза между повторами (мс):", "重复间隔（毫秒）：", "반복 사이 대기 (ms):" } },
        { "speed", new[] { "Speed (1 = normal, 2 = double):", "Velocidade (1 = normal, 2 = dobro):", "Velocidad (1 = normal, 2 = doble):", "Vitesse (1 = normale, 2 = double) :", "Geschwindigkeit (1 = normal, 2 = doppelt):", "Velocità (1 = normale, 2 = doppia):", "Скорость (1 = обычная, 2 = вдвое):", "速度（1 = 正常，2 = 两倍）：", "속도 (1 = 보통, 2 = 2배):" } },
        { "lang", new[] { "Language:", "Idioma:", "Idioma:", "Langue :", "Sprache:", "Lingua:", "Язык:", "语言：", "언어:" } },
        { "ready", new[] { "Ready. {0} records, {1} plays.", "Pronto. {0} grava, {1} reproduz.", "Listo. {0} graba, {1} reproduce.", "Prêt. {0} enregistre, {1} lit.", "Bereit. {0} nimmt auf, {1} spielt ab.", "Pronto. {0} registra, {1} riproduce.", "Готово. {0} — запись, {1} — воспроизведение.", "就绪。{0} 录制，{1} 播放。", "준비 완료. {0} 녹화, {1} 재생." } },
        { "recording", new[] { "RECORDING... press {0} to stop.", "GRAVANDO... aperte {0} para parar.", "GRABANDO... pulsa {0} para detener.", "ENREGISTREMENT... appuyez sur {0} pour arrêter.", "AUFNAHME... {0} drücken zum Beenden.", "REGISTRAZIONE... premi {0} per fermare.", "ЗАПИСЬ... нажмите {0}, чтобы остановить.", "正在录制… 按 {0} 停止。", "녹화 중... {0}을(를) 눌러 중지하세요." } },
        { "recDone", new[] { "Recording finished: {0} actions.", "Gravação finalizada: {0} ações.", "Grabación finalizada: {0} acciones.", "Enregistrement terminé : {0} actions.", "Aufnahme beendet: {0} Aktionen.", "Registrazione terminata: {0} azioni.", "Запись завершена: действий — {0}.", "录制完成：{0} 个动作。", "녹화 완료: {0}개 동작." } },
        { "nothingRec", new[] { "Nothing recorded yet.", "Nada gravado ainda.", "Aún no hay nada grabado.", "Rien n'a encore été enregistré.", "Noch nichts aufgenommen.", "Ancora nulla registrato.", "Пока ничего не записано.", "尚未录制任何内容。", "아직 녹화된 내용이 없습니다." } },
        { "badNum", new[] { "Check the numbers in Repeats, Pause and Speed.", "Confira os números em Repetições, Pausa e Velocidade.", "Revisa los números en Repeticiones, Pausa y Velocidad.", "Vérifiez les nombres dans Répétitions, Pause et Vitesse.", "Prüfe die Zahlen bei Wiederholungen, Pause und Geschwindigkeit.", "Controlla i numeri in Ripetizioni, Pausa e Velocità.", "Проверьте числа в полях «Повторы», «Пауза» и «Скорость».", "请检查重复次数、间隔和速度中的数字。", "반복 횟수, 대기 시간, 속도의 숫자를 확인하세요." } },
        { "playing", new[] { "PLAYING... press {0} to stop.", "REPRODUZINDO... aperte {0} para parar.", "REPRODUCIENDO... pulsa {0} para detener.", "LECTURE... appuyez sur {0} pour arrêter.", "WIEDERGABE... {0} drücken zum Beenden.", "RIPRODUZIONE... premi {0} per fermare.", "ВОСПРОИЗВЕДЕНИЕ... нажмите {0}, чтобы остановить.", "正在播放… 按 {0} 停止。", "재생 중... {0}을(를) 눌러 중지하세요." } },
        { "playDone", new[] { "Playback finished.", "Reprodução finalizada.", "Reproducción finalizada.", "Lecture terminée.", "Wiedergabe beendet.", "Riproduzione terminata.", "Воспроизведение завершено.", "播放完成。", "재생 완료." } },
        { "cleared", new[] { "Macro cleared.", "Macro limpa.", "Macro borrada.", "Macro effacée.", "Makro geleert.", "Macro cancellata.", "Макрос очищен.", "宏已清除。", "매크로를 지웠습니다." } },
        { "nothingSave", new[] { "Nothing to save.", "Nada para salvar.", "Nada que guardar.", "Rien à sauvegarder.", "Nichts zu speichern.", "Niente da salvare.", "Нечего сохранять.", "没有可保存的内容。", "저장할 내용이 없습니다." } },
        { "saved", new[] { "Saved to {0}", "Salvo em {0}", "Guardado en {0}", "Sauvegardé dans {0}", "Gespeichert unter {0}", "Salvato in {0}", "Сохранено: {0}", "已保存到 {0}", "저장됨: {0}" } },
        { "loaded", new[] { "Loaded: {0} actions.", "Carregado: {0} ações.", "Cargado: {0} acciones.", "Chargé : {0} actions.", "Geladen: {0} Aktionen.", "Caricato: {0} azioni.", "Загружено: действий — {0}.", "已加载：{0} 个动作。", "불러옴: {0}개 동작." } },
        { "error", new[] { "Error: {0}", "Erro: {0}", "Error: {0}", "Erreur : {0}", "Fehler: {0}", "Errore: {0}", "Ошибка: {0}", "错误：{0}", "오류: {0}" } },
        { "top", new[] { "Always on top", "Sempre no topo", "Siempre visible", "Toujours visible", "Immer im Vordergrund", "Sempre in primo piano", "Поверх всех окон", "窗口置顶", "항상 위에" } },
        { "hkRec", new[] { "Record", "Gravar", "Grabar", "Enreg.", "Aufnahme", "Registra", "Запись", "录制", "녹화" } },
        { "hkPlay", new[] { "Play", "Reproduzir", "Reproducir", "Lecture", "Wiedergabe", "Riproduci", "Воспроизв.", "播放", "재생" } },
        { "capture", new[] { "Press the new key or a mouse button (3, 4 or 5)... Esc cancels.", "Aperte a nova tecla ou um botão do mouse (3, 4 ou 5)... Esc cancela.", "Pulsa la nueva tecla o un botón del ratón (3, 4 o 5)... Esc cancela.", "Appuyez sur la nouvelle touche ou un bouton de souris (3, 4 ou 5)... Échap annule.", "Neue Taste oder eine Maustaste (3, 4 oder 5) drücken... Esc bricht ab.", "Premi il nuovo tasto o un pulsante del mouse (3, 4 o 5)... Esc annulla.", "Нажмите новую клавишу или кнопку мыши (3, 4 или 5)... Esc — отмена.", "请按新的按键或鼠标按键（3、4 或 5）… 按 Esc 取消。", "새 키 또는 마우스 버튼(3, 4 또는 5)을 누르세요... Esc로 취소." } },
        { "hkTaken", new[] { "{0} is already assigned to the other action.", "{0} já está em uso pela outra ação.", "{0} ya está asignada a la otra acción.", "{0} est déjà utilisée pour l'autre action.", "{0} ist bereits der anderen Aktion zugewiesen.", "{0} è già assegnato all'altra azione.", "{0} уже назначена на другое действие.", "{0} 已分配给另一个操作。", "{0}은(는) 이미 다른 동작에 지정되어 있습니다." } },
        { "hkSet", new[] { "Hotkey set: {0}", "Atalho definido: {0}", "Atajo definido: {0}", "Raccourci défini : {0}", "Tastenkürzel festgelegt: {0}", "Scorciatoia impostata: {0}", "Горячая клавиша задана: {0}", "快捷键已设置：{0}", "단축키 설정됨: {0}" } },
        { "invalid", new[] { "Invalid macro file.", "Arquivo de macro inválido.", "Archivo de macro no válido.", "Fichier de macro invalide.", "Ungültige Makrodatei.", "File macro non valido.", "Недопустимый файл макроса.", "无效的宏文件。", "잘못된 매크로 파일입니다." } },
        { "hookFail", new[] { "Could not enable global hotkeys. Try running as Administrator.", "Não consegui ativar os atalhos globais. Tente abrir como Administrador.", "No se pudieron activar los atajos globales. Prueba a ejecutar como administrador.", "Impossible d'activer les raccourcis globaux. Essayez de lancer en administrateur.", "Globale Tastenkürzel konnten nicht aktiviert werden. Als Administrator ausführen.", "Impossibile attivare le scorciatoie globali. Prova a eseguire come amministratore.", "Не удалось включить глобальные горячие клавиши. Запустите от имени администратора.", "无法启用全局快捷键。请尝试以管理员身份运行。", "전역 단축키를 활성화할 수 없습니다. 관리자 권한으로 실행해 보세요." } },
        { "press", new[] { "press", "apertar", "pulsar", "appuyer", "drücken", "premi", "нажатие", "按下", "누름" } },
        { "release", new[] { "release", "soltar", "soltar", "relâcher", "loslassen", "rilascia", "отпускание", "松开", "뗌" } },
        { "keyW", new[] { "key", "tecla", "tecla", "touche", "Taste", "tasto", "клавиша", "按键", "키" } },
        { "mouseW", new[] { "mouse", "mouse", "ratón", "souris", "Maus", "mouse", "мышь", "鼠标", "마우스" } },
        { "btnL", new[] { "left", "esquerdo", "izquierdo", "gauche", "links", "sinistro", "левая", "左键", "왼쪽" } },
        { "btnR", new[] { "right", "direito", "derecho", "droit", "rechts", "destro", "правая", "右键", "오른쪽" } },
        { "btnM", new[] { "middle", "meio", "central", "milieu", "Mitte", "centrale", "средняя", "中键", "가운데" } },
        { "at", new[] { "at", "em", "en", "à", "bei", "in", "в", "于", "위치" } }
    };

    string lang = "en";
    Func<string> statusFn;
    Color statusColor;

    string T(string key)
    {
        int i = Array.IndexOf(Codes, lang);
        if (i < 0) i = 0;
        string[] a;
        return Tr.TryGetValue(key, out a) ? a[i] : key;
    }

    static string SettingsPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                            Path.Combine("MouseKeyboard", "language.txt"));
    }

    static string LoadLang()
    {
        try
        {
            string c = File.ReadAllText(SettingsPath()).Trim();
            if (Array.IndexOf(Codes, c) >= 0) return c;
        }
        catch { }
        return "en"; // primeira vez: ingles
    }

    static void SaveLang(string code)
    {
        try
        {
            string p = SettingsPath();
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, code);
        }
        catch { }
    }

    static string HotkeysPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                            Path.Combine("MouseKeyboard", "hotkeys.txt"));
    }

    static string HkToText(Hotkey h) { return (h.Mouse ? "M" : "K") + ":" + h.Code; }

    static Hotkey HkFromText(string t)
    {
        string[] v = t.Trim().Split(new char[] { ':' });
        int code = int.Parse(v[1]);
        bool mouse = v[0] == "M";
        if (mouse ? (code < 4 || code > 6) : (code < 1 || code > 254 || IsModifier(code) || code == 0x1B))
            throw new FormatException();
        return new Hotkey(mouse, code);
    }

    void LoadHotkeys()
    {
        Hotkey r = new Hotkey(false, 0x76), p = new Hotkey(false, 0x77); // padrao: F7 e F8
        try
        {
            foreach (string line in File.ReadAllLines(HotkeysPath()))
            {
                string[] kv = line.Split(new char[] { '=' });
                if (kv.Length != 2) continue;
                if (kv[0].Trim() == "rec") r = HkFromText(kv[1]);
                else if (kv[0].Trim() == "play") p = HkFromText(kv[1]);
            }
            if (r.Id == p.Id) { r = new Hotkey(false, 0x76); p = new Hotkey(false, 0x77); }
        }
        catch { r = new Hotkey(false, 0x76); p = new Hotkey(false, 0x77); }
        hkRec = r;
        hkPlay = p;
    }

    void SaveHotkeys()
    {
        try
        {
            string path = HotkeysPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "rec=" + HkToText(hkRec) + "\r\nplay=" + HkToText(hkPlay) + "\r\n");
        }
        catch { }
    }

    static bool IsModifier(int vk)
    {
        return vk == 0x10 || vk == 0x11 || vk == 0x12 || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C;
    }

    string HkName(Hotkey h)
    {
        if (h.Mouse)
        {
            string w = T("mouseW");
            return char.ToUpper(w[0]) + w.Substring(1) + " " + (h.Code - 1);   // 4 -> 3, 5 -> 4, 6 -> 5
        }
        int vk = h.Code;
        if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A)) return ((char)vk).ToString();
        if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
        return ((Keys)vk).ToString();
    }

    // ---------- estado ----------
    HookProc kbProc, msProc;
    IntPtr kbHook = IntPtr.Zero, msHook = IntPtr.Zero;

    List<MacroEvent> events = new List<MacroEvent>();
    Dictionary<int, MacroEvent> heldKeys = new Dictionary<int, MacroEvent>();
    HashSet<string> hotHeld = new HashSet<string>();
    Hotkey hkRec, hkPlay;
    int capturing;   // 0 = nao, 1 = definindo tecla de gravar, 2 = definindo tecla de reproduzir
    Stopwatch recWatch;
    bool recording, playing;
    double totalMs;   // duracao total da gravacao (ate apertar F7 para parar)
    ManualResetEvent stopEvt = new ManualResetEvent(false);

    // ---------- interface ----------
    Button btnRec, btnPlay, btnClear, btnSave, btnLoad, btnHkRec, btnHkPlay;
    Panel box;
    CheckBox chkMouse, chkTop;
    Label lblLoops, lblGap, lblSpeed, lblLang;
    TextBox txtLoops, txtGap, txtSpeed;
    ComboBox cmbLang;
    Label lblStatus;
    ListBox list;

    public MacroForm()
    {
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Mouse&Keyboard";
        ClientSize = new Size(560, 500);
        TopMost = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        lang = LoadLang();
        LoadHotkeys();

        btnRec = MakeButton(10, 10, 120, ToggleRecord);
        btnPlay = MakeButton(135, 10, 130, TogglePlay);
        btnClear = MakeButton(270, 10, 80, ClearMacro);
        btnSave = MakeButton(355, 10, 80, SaveMacro);
        btnLoad = MakeButton(440, 10, 80, LoadMacro);

        box = new Panel();
        box.SetBounds(10, 48, 540, 116);
        box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(box);

        chkMouse = new CheckBox();
        chkMouse.Checked = true;
        chkMouse.SetBounds(12, 8, 176, 22);
        box.Controls.Add(chkMouse);

        btnHkRec = MakeHotkeyButton(190, 0, 87, delegate { StartCapture(1); });
        btnHkPlay = MakeHotkeyButton(281, 0, 87, delegate { StartCapture(2); });

        lblLoops = AddLabel(box, 43);
        txtLoops = AddField(box, "1", 40);
        lblGap = AddLabel(box, 69);
        txtGap = AddField(box, "0", 66);
        lblSpeed = AddLabel(box, 95);
        txtSpeed = AddField(box, "1", 92);

        lblLang = new Label();
        lblLang.SetBounds(378, 10, 152, 20);
        lblLang.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        box.Controls.Add(lblLang);

        // idiomas em ordem alfabetica pelo nome em ingles (EUA)
        LangItem[] langs = new LangItem[] {
            new LangItem("zh", "Chinese", "中文"),
            new LangItem("en", "English", "English"),
            new LangItem("fr", "French", "Français"),
            new LangItem("de", "German", "Deutsch"),
            new LangItem("it", "Italian", "Italiano"),
            new LangItem("ko", "Korean", "한국어"),
            new LangItem("pt", "Portuguese", "Português"),
            new LangItem("ru", "Russian", "Русский"),
            new LangItem("es", "Spanish", "Español")
        };
        Array.Sort(langs, delegate (LangItem a, LangItem b) { return string.CompareOrdinal(a.English, b.English); });

        cmbLang = new ComboBox();
        cmbLang.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbLang.DropDownWidth = 210;
        cmbLang.SetBounds(378, 32, 152, 24);
        cmbLang.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        foreach (LangItem li in langs) cmbLang.Items.Add(li);
        for (int i = 0; i < cmbLang.Items.Count; i++)
            if (((LangItem)cmbLang.Items[i]).Code == lang) cmbLang.SelectedIndex = i;
        box.Controls.Add(cmbLang);

        chkTop = new CheckBox();
        chkTop.SetBounds(378, 62, 152, 22);
        chkTop.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        chkTop.CheckedChanged += delegate { TopMost = chkTop.Checked; };
        box.Controls.Add(chkTop);

        lblStatus = new Label();
        lblStatus.SetBounds(10, 166, 540, 22);
        lblStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(lblStatus);

        list = new ListBox();
        list.SetBounds(10, 192, 540, 273);
        list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(list);

        Label assinatura = new Label();
        assinatura.Text = "AliginigenaOF";
        assinatura.Font = new Font("Segoe Script", 13f, FontStyle.Bold);
        assinatura.ForeColor = Color.FromArgb(90, 90, 110);
        assinatura.TextAlign = ContentAlignment.MiddleRight;
        assinatura.SetBounds(300, 466, 250, 32);
        assinatura.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        Controls.Add(assinatura);

        MinimumSize = Size;
        Shown += delegate { AlignFields(); };
        timeBeginPeriod(1);

        SetStatus(StatusReady, Color.FromArgb(0, 140, 70));
        ApplyLanguage();
        cmbLang.SelectedIndexChanged += OnLangChanged;

        kbProc = KeyboardHook;
        msProc = MouseHook;
        IntPtr mod = GetModuleHandle(Process.GetCurrentProcess().MainModule.ModuleName);
        kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, kbProc, mod, 0);
        msHook = SetWindowsHookEx(WH_MOUSE_LL, msProc, mod, 0);
        if (kbHook == IntPtr.Zero)
            SetStatus(delegate () { return T("hookFail"); }, Color.Firebrick);
    }

    static void SetProcessDPIAwareSafe()
    {
        try { SetProcessDPIAware(); } catch { }
    }

    void OnLangChanged(object sender, EventArgs e)
    {
        LangItem li = cmbLang.SelectedItem as LangItem;
        if (li == null) return;
        lang = li.Code;
        SaveLang(lang);
        ApplyLanguage();
        AlignFields();
    }

    // aproxima as caixas de valores do texto de cada opcao
    void AlignFields()
    {
        int w = Math.Max(lblLoops.PreferredWidth, Math.Max(lblGap.PreferredWidth, lblSpeed.PreferredWidth));
        float sc = 1f;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;
        int x = lblLoops.Left + w + (int)(8 * sc);
        txtLoops.Left = x;
        txtGap.Left = x;
        txtSpeed.Left = x;
    }

    void ApplyLanguage()
    {
        string fam = lang == "zh" ? "Microsoft YaHei UI" : (lang == "ko" ? "Malgun Gothic" : "Segoe UI");
        bool cjk = (lang == "zh" || lang == "ko");
        Font = new Font(fam, 9f);
        list.Font = new Font(cjk ? fam : "Consolas", 9.5f);

        btnRec.Text = recording ? T("stop") : T("rec");
        btnPlay.Text = playing ? T("stop") : T("play");
        UpdateHotkeyUi();
        btnClear.Text = T("clear");
        btnSave.Text = T("save");
        btnLoad.Text = T("load");
        chkMouse.Text = T("mouse");
        chkTop.Text = T("top");
        lblLoops.Text = T("loops");
        lblGap.Text = T("gap");
        lblSpeed.Text = T("speed");
        lblLang.Text = T("lang");
        lblStatus.Text = statusFn();
        lblStatus.ForeColor = statusColor;
        RefreshList();
    }

    Button MakeButton(int x, int y, int w, Action onClick)
    {
        Button b = new Button();
        b.SetBounds(x, y, w, 30);
        b.Click += delegate { onClick(); };
        b.TabStop = false;
        Controls.Add(b);
        return b;
    }

    Button MakeHotkeyButton(int x, int y, int w, Action onClick)
    {
        Button b = new Button();
        b.SetBounds(x, y, w, 36);
        b.Font = new Font(Font.FontFamily, 8f);
        b.UseMnemonic = false;
        b.TabStop = false;
        b.Click += delegate { onClick(); };
        box.Controls.Add(b);
        return b;
    }

    string StatusReady() { return string.Format(T("ready"), HkName(hkRec), HkName(hkPlay)); }

    void UpdateHotkeyUi()
    {
        btnHkRec.Text = T("hkRec") + "\n" + (capturing == 1 ? "..." : HkName(hkRec));
        btnHkPlay.Text = T("hkPlay") + "\n" + (capturing == 2 ? "..." : HkName(hkPlay));
        if (statusFn != null) lblStatus.Text = statusFn();
    }

    void StartCapture(int which)
    {
        if (recording || playing) return;
        if (capturing == which) { EndCapture(); return; }
        capturing = which;
        UpdateHotkeyUi();
        SetStatus(delegate () { return T("capture"); }, Color.DarkOrange);
    }

    void EndCapture()
    {
        capturing = 0;
        SetStatus(StatusReady, Color.FromArgb(0, 140, 70));
        UpdateHotkeyUi();
    }

    void AssignHotkey(bool mouse, int code)
    {
        Hotkey other = (capturing == 1) ? hkPlay : hkRec;
        Hotkey h = new Hotkey(mouse, code);
        if (other.Id == h.Id)
        {
            EndCapture();
            string nm = HkName(h);
            SetStatus(delegate () { return string.Format(T("hkTaken"), nm); }, Color.DarkOrange);
            return;
        }
        if (capturing == 1) hkRec = h; else hkPlay = h;
        hotHeld.Add(h.Id);   // consome auto-repeat e o "soltar" desta tecla
        SaveHotkeys();
        EndCapture();
        string name = HkName(h);
        SetStatus(delegate () { return string.Format(T("hkSet"), name); }, Color.FromArgb(0, 140, 70));
    }

    // retorna true se o evento era um atalho (e deve ser consumido)
    bool TryHotkey(bool mouse, int code, bool down, bool up)
    {
        int which = 0;
        if (hkRec.Mouse == mouse && hkRec.Code == code) which = 1;
        else if (hkPlay.Mouse == mouse && hkPlay.Code == code) which = 2;
        if (which == 0) return false;
        string id = (mouse ? "M" : "K") + code;
        if (down)
        {
            if (!hotHeld.Contains(id))
            {
                hotHeld.Add(id);
                if (which == 1) ToggleRecord(); else TogglePlay();
            }
        }
        else if (up)
        {
            hotHeld.Remove(id);
        }
        return true;
    }

    Label AddLabel(Panel parent, int y)
    {
        Label l = new Label();
        l.AutoSize = true;
        l.SetBounds(12, y, 270, 20);
        parent.Controls.Add(l);
        return l;
    }

    TextBox AddField(Panel parent, string value, int y)
    {
        TextBox t = new TextBox();
        t.Text = value;
        t.SetBounds(288, y, 80, 22);
        parent.Controls.Add(t);
        return t;
    }

    void SetStatus(Func<string> fn, Color c)
    {
        statusFn = fn;
        statusColor = c;
        lblStatus.Text = fn();
        lblStatus.ForeColor = c;
    }

    // ---------- hooks ----------
    IntPtr KeyboardHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            bool injected = (k.flags & 0x10) != 0;
            int msg = wParam.ToInt32();
            bool down = (msg == 0x100 || msg == 0x104);
            bool up = (msg == 0x101 || msg == 0x105);
            int vk = (int)k.vkCode;

            if (!injected)
            {
                // definindo uma nova tecla de atalho
                if (capturing != 0 && down)
                {
                    if (vk == 0x1B) { EndCapture(); return (IntPtr)1; }
                    if (!IsModifier(vk)) { AssignHotkey(false, vk); return (IntPtr)1; }
                }

                // atalhos de gravar/reproduzir: nao repassa a tecla ao jogo
                if ((down || up) && TryHotkey(false, vk, down, up)) return (IntPtr)1;

                if (recording && (down || up))
                {
                    if (down && heldKeys.ContainsKey(vk)) return CallNextHookEx(kbHook, nCode, wParam, lParam);
                    MacroEvent ev = new MacroEvent();
                    ev.Type = 0;
                    ev.Down = down;
                    ev.Vk = vk;
                    ev.Scan = (int)k.scanCode;
                    ev.Ext = (k.flags & 0x01) != 0;
                    ev.T = Stamp();
                    if (down) heldKeys[vk] = ev; else heldKeys.Remove(vk);
                    AddEvent(ev);
                }
            }
        }
        return CallNextHookEx(kbHook, nCode, wParam, lParam);
    }

    IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            MSLLHOOKSTRUCT m = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
            bool injected = (m.flags & 0x01) != 0;
            if (!injected)
            {
                int msg = wParam.ToInt32();
                int btn = -1;
                int mcode = 0;   // 4 = botao do meio, 5 = X1, 6 = X2
                bool down = false;
                switch (msg)
                {
                    case 0x201: btn = 0; down = true; break;
                    case 0x202: btn = 0; down = false; break;
                    case 0x204: btn = 1; down = true; break;
                    case 0x205: btn = 1; down = false; break;
                    case 0x207: btn = 2; mcode = 4; down = true; break;
                    case 0x208: btn = 2; mcode = 4; down = false; break;
                    case 0x20B:
                    case 0x20C:
                        {
                            int xb = (int)((m.mouseData >> 16) & 0xFFFF);
                            mcode = (xb == 1) ? 5 : ((xb == 2) ? 6 : 0);
                            down = (msg == 0x20B);
                            break;
                        }
                }

                if (mcode != 0)
                {
                    if (capturing != 0 && down) { AssignHotkey(true, mcode); return (IntPtr)1; }
                    if (TryHotkey(true, mcode, down, !down)) return (IntPtr)1;
                }

                if (btn >= 0 && recording && chkMouse.Checked)
                {
                    MacroEvent ev = new MacroEvent();
                    ev.Type = 1;
                    ev.Down = down;
                    ev.Btn = btn;
                    ev.X = m.x;
                    ev.Y = m.y;
                    ev.T = Stamp();
                    AddEvent(ev);
                }
            }
        }
        return CallNextHookEx(msHook, nCode, wParam, lParam);
    }

    double Stamp()
    {
        if (recWatch == null) recWatch = Stopwatch.StartNew();
        return recWatch.Elapsed.TotalMilliseconds;
    }

    void AddEvent(MacroEvent ev)
    {
        events.Add(ev);
        list.Items.Add(Describe(ev));
        list.TopIndex = Math.Max(0, list.Items.Count - 1);
    }

    string Describe(MacroEvent ev)
    {
        string acao = ev.Down ? T("press") : T("release");
        string t = ((int)ev.T).ToString().PadLeft(7) + " ms  ";
        if (ev.Type == 0)
            return t + T("keyW") + " " + ((Keys)ev.Vk).ToString() + " (" + acao + ")";
        string[] nomes = { T("btnL"), T("btnR"), T("btnM") };
        return t + T("mouseW") + " " + nomes[ev.Btn] + " " + T("at") + " (" + ev.X + "," + ev.Y + ") (" + acao + ")";
    }

    void RefreshList()
    {
        list.Items.Clear();
        foreach (MacroEvent ev in events) list.Items.Add(Describe(ev));
    }

    // ---------- gravar ----------
    void ToggleRecord()
    {
        if (playing || capturing != 0) return;
        if (!recording)
        {
            events.Clear();
            heldKeys.Clear();
            list.Items.Clear();
            recWatch = null;
            totalMs = 0;
            recording = true;
            btnRec.Text = T("stop");
            SetStatus(delegate () { return string.Format(T("recording"), HkName(hkRec)); }, Color.Firebrick);
        }
        else
        {
            recording = false;
            // solta teclas que ainda estavam apertadas ao parar
            double now = Stamp();
            totalMs = now;   // inclui o tempo parado no final
            foreach (KeyValuePair<int, MacroEvent> kv in new List<KeyValuePair<int, MacroEvent>>(heldKeys))
            {
                MacroEvent ev = new MacroEvent();
                ev.Type = 0; ev.Down = false; ev.Vk = kv.Value.Vk; ev.Scan = kv.Value.Scan;
                ev.Ext = kv.Value.Ext; ev.T = now;
                AddEvent(ev);
            }
            heldKeys.Clear();
            btnRec.Text = T("rec");
            int n = events.Count;
            SetStatus(delegate () { return string.Format(T("recDone"), n); }, Color.FromArgb(0, 140, 70));
        }
    }

    // ---------- reproduzir ----------
    void TogglePlay()
    {
        if (recording || capturing != 0) return;
        if (!playing)
        {
            if (events.Count == 0)
            {
                SetStatus(delegate () { return T("nothingRec"); }, Color.DarkOrange);
                return;
            }
            int loops; double gap, speed;
            if (!int.TryParse(txtLoops.Text, out loops) || loops < 0 ||
                !double.TryParse(txtGap.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out gap) || gap < 0 ||
                !double.TryParse(txtSpeed.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out speed) || speed <= 0)
            {
                SetStatus(delegate () { return T("badNum"); }, Color.Firebrick);
                return;
            }
            playing = true;
            stopEvt.Reset();
            btnPlay.Text = T("stop");
            SetStatus(delegate () { return string.Format(T("playing"), HkName(hkPlay)); }, Color.RoyalBlue);
            List<MacroEvent> copy = new List<MacroEvent>(events);
            double total = totalMs;
            if (copy[copy.Count - 1].T > total) total = copy[copy.Count - 1].T;
            Thread th = new Thread(delegate () { PlayLoop(copy, loops, gap, speed, total); });
            th.IsBackground = true;
            th.Start();
        }
        else
        {
            stopEvt.Set();
        }
    }

    void PlayLoop(List<MacroEvent> evs, int loops, double gap, double speed, double total)
    {
        HashSet<int> keysDown = new HashSet<int>();
        Dictionary<int, MacroEvent> keyInfo = new Dictionary<int, MacroEvent>();
        HashSet<int> btnsDown = new HashSet<int>();
        MacroEvent lastMouse = null;
        try
        {
            int count = 0;
            while (!stopEvt.WaitOne(0) && (loops == 0 || count < loops))
            {
                Stopwatch sw = Stopwatch.StartNew();
                foreach (MacroEvent ev in evs)
                {
                    double wait = ev.T / speed - sw.Elapsed.TotalMilliseconds;
                    if (wait > 0 && stopEvt.WaitOne((int)Math.Round(wait))) break;
                    if (stopEvt.WaitOne(0)) break;

                    if (ev.Type == 0)
                    {
                        SendKey(ev);
                        if (ev.Down) { keysDown.Add(ev.Vk); keyInfo[ev.Vk] = ev; }
                        else keysDown.Remove(ev.Vk);
                    }
                    else
                    {
                        SendMouse(ev);
                        if (ev.Down) { btnsDown.Add(ev.Btn); lastMouse = ev; }
                        else btnsDown.Remove(ev.Btn);
                    }
                }
                if (stopEvt.WaitOne(0)) break;
                bool last = (loops != 0 && count + 1 >= loops);
                if (!last)
                {
                    // espera o resto do tempo gravado (parado no final) antes da proxima repeticao
                    double remain = total / speed - sw.Elapsed.TotalMilliseconds;
                    if (remain > 0 && stopEvt.WaitOne((int)Math.Round(remain))) break;
                    if (gap > 0 && stopEvt.WaitOne((int)gap)) break;
                }
                count++;
            }
        }
        finally
        {
            // solta tudo que ficou preso
            foreach (int vk in keysDown)
            {
                MacroEvent up = new MacroEvent();
                up.Type = 0; up.Down = false; up.Vk = vk;
                up.Scan = keyInfo[vk].Scan; up.Ext = keyInfo[vk].Ext;
                SendKey(up);
            }
            foreach (int b in btnsDown)
            {
                MacroEvent up = new MacroEvent();
                up.Type = 1; up.Down = false; up.Btn = b;
                up.X = lastMouse != null ? lastMouse.X : 0;
                up.Y = lastMouse != null ? lastMouse.Y : 0;
                SendMouse(up);
            }
            playing = false;
            try
            {
                BeginInvoke((Action)delegate
                {
                    btnPlay.Text = T("play");
                    SetStatus(delegate () { return T("playDone"); }, Color.FromArgb(0, 140, 70));
                });
            }
            catch { }
        }
    }

    static void SendKey(MacroEvent ev)
    {
        ushort scan = (ushort)ev.Scan;
        if (scan == 0) scan = (ushort)MapVirtualKey((uint)ev.Vk, 0);
        uint flags = 0x0008; // KEYEVENTF_SCANCODE
        if (ev.Ext) flags |= 0x0001; // KEYEVENTF_EXTENDEDKEY
        if (!ev.Down) flags |= 0x0002; // KEYEVENTF_KEYUP
        INPUT[] inp = new INPUT[1];
        inp[0].type = 1;
        inp[0].U.ki.wVk = 0;
        inp[0].U.ki.wScan = scan;
        inp[0].U.ki.dwFlags = flags;
        SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
    }

    static void SendMouse(MacroEvent ev)
    {
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
        uint flags = 0x8000 | 0x0001; // ABSOLUTE | MOVE
        if (ev.Btn == 0) flags |= ev.Down ? 0x0002u : 0x0004u;
        else if (ev.Btn == 1) flags |= ev.Down ? 0x0008u : 0x0010u;
        else flags |= ev.Down ? 0x0020u : 0x0040u;
        INPUT[] inp = new INPUT[1];
        inp[0].type = 0;
        inp[0].U.mi.dx = (int)((long)ev.X * 65535 / Math.Max(1, sw - 1));
        inp[0].U.mi.dy = (int)((long)ev.Y * 65535 / Math.Max(1, sh - 1));
        inp[0].U.mi.dwFlags = flags;
        SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
    }

    // ---------- arquivo ----------
    void ClearMacro()
    {
        if (recording || playing) return;
        events.Clear();
        totalMs = 0;
        list.Items.Clear();
        SetStatus(delegate () { return T("cleared"); }, Color.FromArgb(0, 140, 70));
    }

    void SaveMacro()
    {
        if (events.Count == 0)
        {
            SetStatus(delegate () { return T("nothingSave"); }, Color.DarkOrange);
            return;
        }
        SaveFileDialog d = new SaveFileDialog();
        d.Filter = "Macro (*.macro)|*.macro";
        d.DefaultExt = "macro";
        DialogResult r;
        try { r = d.ShowDialog(this); }
        catch (Exception ex)
        {
            string m = ex.Message;
            SetStatus(delegate () { return string.Format(T("error"), m); }, Color.Firebrick);
            return;
        }
        if (r != DialogResult.OK) return;
        StringBuilder sb = new StringBuilder();
        CultureInfo ci = CultureInfo.InvariantCulture;
        sb.AppendLine("#TOTAL;" + totalMs.ToString("R", ci));
        foreach (MacroEvent e in events)
        {
            sb.AppendLine(string.Join(";", new string[] {
                e.Type.ToString(), e.Down ? "1" : "0", e.Vk.ToString(), e.Scan.ToString(),
                e.Ext ? "1" : "0", e.Btn.ToString(), e.X.ToString(), e.Y.ToString(),
                e.T.ToString("R", ci) }));
        }
        try { File.WriteAllText(d.FileName, sb.ToString()); }
        catch (Exception ex)
        {
            string m = ex.Message;
            SetStatus(delegate () { return string.Format(T("error"), m); }, Color.Firebrick);
            return;
        }
        string path = d.FileName;
        SetStatus(delegate () { return string.Format(T("saved"), path); }, Color.FromArgb(0, 140, 70));
    }

    void LoadMacro()
    {
        if (recording || playing) return;
        OpenFileDialog d = new OpenFileDialog();
        d.Filter = "Macro (*.macro)|*.macro";
        DialogResult r;
        try { r = d.ShowDialog(this); }
        catch (Exception ex)
        {
            string m = ex.Message;
            SetStatus(delegate () { return string.Format(T("error"), m); }, Color.Firebrick);
            return;
        }
        if (r != DialogResult.OK) return;
        try
        {
            List<MacroEvent> loaded = new List<MacroEvent>();
            double loadedTotal = 0;
            CultureInfo ci = CultureInfo.InvariantCulture;
            foreach (string line in File.ReadAllLines(d.FileName))
            {
                if (line.Trim().Length == 0) continue;
                if (line.StartsWith("#TOTAL;"))
                {
                    loadedTotal = double.Parse(line.Substring(7), ci);
                    continue;
                }
                string[] p = line.Split(new char[] { ';' });
                MacroEvent e = new MacroEvent();
                e.Type = int.Parse(p[0]); e.Down = p[1] == "1"; e.Vk = int.Parse(p[2]);
                e.Scan = int.Parse(p[3]); e.Ext = p[4] == "1"; e.Btn = int.Parse(p[5]);
                e.X = int.Parse(p[6]); e.Y = int.Parse(p[7]); e.T = double.Parse(p[8], ci);
                loaded.Add(e);
            }
            events = loaded;
            totalMs = loadedTotal;
            RefreshList();
            int n = events.Count;
            SetStatus(delegate () { return string.Format(T("loaded"), n); }, Color.FromArgb(0, 140, 70));
        }
        catch
        {
            SetStatus(delegate () { return T("invalid"); }, Color.Firebrick);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        stopEvt.Set();
        if (kbHook != IntPtr.Zero) UnhookWindowsHookEx(kbHook);
        if (msHook != IntPtr.Zero) UnhookWindowsHookEx(msHook);
        timeEndPeriod(1);
        base.OnFormClosed(e);
    }

    [STAThread]
    static void Main()
    {
        SetProcessDPIAwareSafe();
        Application.EnableVisualStyles();
        Application.Run(new MacroForm());
    }
}
