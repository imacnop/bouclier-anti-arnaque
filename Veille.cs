// Mode veille : surveille la fenêtre au premier plan et alerte en cas de fausse alerte « support Microsoft ».
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Win32
{
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    public const int WM_HOTKEY = 0x0312;
    public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;

    // Passer devant une fenêtre plein écran : Windows ne l'autorise qu'après une « touche » utilisateur.
    public static void ForcerPremierPlan(Form f)
    {
        keybd_event(0x12, 0, 0, UIntPtr.Zero);       // Alt enfoncé
        keybd_event(0x12, 0, 2, UIntPtr.Zero);       // Alt relâché
        SetForegroundWindow(f.Handle);
        f.Activate();
    }
}

public static class Detecteur
{
    // Suffisent seuls : phrases typiques des arnaques.
    static readonly string[] Forts = {
        "ordinateur bloque", "ordinateur a ete bloque", "pc a ete bloque", "pc est bloque",
        "acces a ce pc", "ordinateur est infecte", "pc est infecte", "virus detecte", "virus detectes",
        "appelez le support", "appelez microsoft", "appelez immediatement", "contactez le support",
        "support technique microsoft", "assistance technique microsoft", "numero gratuit",
        "computer has been blocked", "computer is blocked", "computer has been locked", "pc has been blocked",
        "computer is infected", "call microsoft", "call support", "call the support", "toll free",
        "ordinateur a ete verrouille", "ordinateur est verrouille", "pc a ete verrouille", "pc est verrouille",
        "acces a ce systeme", "systeme infecte", "systeme est infecte", "logiciel espion de type",
        "appeler l'assistance", "appelez l'assistance", "appelez le support", "contactez l'assistance"
    };
    // Une « marque » de sécurité + un mot d'alarme dans le même titre = fausse alerte typique
    // (ex. « Windows-Defender - Avertissement de sécurité »), même sans plein écran.
    static readonly string[] Marques = {
        "defender", "securite windows", "windows security", "centre de securite", "security center",
        "pare feu", "firewall"
    };
    static readonly string[] Alarmes = {
        "avertissement", "alerte", "alert", "warning", "bloque", "blocked", "infecte", "infected",
        "verrouille", "locked", "menace", "threat", "virus", "cheval de troie", "trojan", "espion", "spyware"
    };
    // Suspects seulement si la page est en plein écran ou affiche un numéro de téléphone.
    static readonly string[] Faibles = {
        "windows defender", "microsoft defender", "securite windows", "windows security",
        "support microsoft", "microsoft support", "assistance windows", "windows support",
        "alerte de securite", "alerte securite", "security alert", "security warning", "avertissement de securite",
        "pare feu", "firewall", "cheval de troie", "trojan", "spyware", "logiciel espion", "pornographique",
        "erreur critique", "critical error", "virus", "blocked", "bloque"
    };
    // Au moins 9 chiffres séparés par des espaces / points / tirets : un numéro de téléphone.
    static readonly Regex Telephone = new Regex(@"(?:\+?\d[\s.\-/]?){9,}", RegexOptions.Compiled);

    public static string Normaliser(string s)
    {
        string d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (char c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (c == '​') continue; // espace invisible dans « Microsoft​ Edge »
            if (c == '’') { sb.Append('\''); continue; }
            // « Windows-Defender », « Pare_feu », « Alerte|Sécurité » : séparateurs = espaces
            if (c == '-' || c == '_' || c == '|' || c == '–' || c == '—' || c == '.') { sb.Append(' '); continue; }
            sb.Append(c);
        }
        return Regex.Replace(sb.ToString(), @"\s+", " ");
    }

    static bool Contient(string t, string[] mots)
    {
        foreach (string m in mots) if (t.Contains(m)) return true;
        return false;
    }

    // Décision à partir du titre et du plein écran (séparée pour pouvoir la tester).
    public static bool TitreSuspect(string titre, bool pleinEcran)
    {
        if (string.IsNullOrEmpty(titre)) return false;
        string t = Normaliser(titre);
        bool tel = Telephone.IsMatch(titre);
        if (Contient(t, Forts)) return true;
        if (Contient(t, Marques) && Contient(t, Alarmes)) return true;
        if (Contient(t, Faibles) && (pleinEcran || tel)) return true;
        if (tel && pleinEcran) return true;
        return false;
    }

    public static string NomProcessus(IntPtr h)
    {
        uint pid;
        Win32.GetWindowThreadProcessId(h, out pid);
        try { return Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); }
        catch { return ""; }
    }

    public static bool EstPleinEcran(IntPtr h)
    {
        Win32.RECT r;
        if (!Win32.GetWindowRect(h, out r)) return false;
        Rectangle ecran = Screen.FromHandle(h).Bounds;
        return r.Left <= ecran.Left && r.Top <= ecran.Top && r.Right >= ecran.Right && r.Bottom >= ecran.Bottom;
    }

    public static string Titre(IntPtr h)
    {
        var sb = new StringBuilder(512);
        Win32.GetWindowText(h, sb, sb.Capacity);
        return sb.ToString();
    }
}

// Fenêtre cachée : icône près de l'horloge, minuterie de surveillance, touche Ctrl+Alt+A.
class Veille : Form
{
    const int IdTouche = 1;
    readonly NotifyIcon icone;
    readonly Timer minuterie;
    readonly HashSet<string> ignores = new HashSet<string>();
    AlerteArnaque alerte;

    public Veille()
    {
        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        Opacity = 0;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Fermer une arnaque maintenant (Ctrl+Alt+A)", null, (s, e) => Program.LancerUrgence());
        menu.Items.Add("Voir une alerte d'essai", null, (s, e) => Alerter(IntPtr.Zero, "essai"));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Désactiver la protection", null, (s, e) =>
        {
            if (MessageBox.Show("Désactiver la protection anti-arnaque ?", "Bouclier Anti-Arnaque",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try { Process.Start(Application.ExecutablePath, "/desinstaller"); } catch { }
            }
        });

        Icon ico = null;
        try { ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        icone = new NotifyIcon
        {
            Icon = ico ?? SystemIcons.Shield,
            Text = "Bouclier Anti-Arnaque : protection active",
            ContextMenuStrip = menu,
            Visible = true
        };
        icone.DoubleClick += (s, e) => Program.LancerUrgence();

        minuterie = new Timer { Interval = 1500 };
        minuterie.Tick += (s, e) => Verifier();
        minuterie.Start();
    }

    protected override void SetVisibleCore(bool value)
    {
        if (!IsHandleCreated) CreateHandle();
        base.SetVisibleCore(false); // jamais visible
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Win32.RegisterHotKey(Handle, IdTouche, Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_NOREPEAT, (uint)Keys.A);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Win32.WM_HOTKEY && m.WParam.ToInt32() == IdTouche) Program.LancerUrgence();
        base.WndProc(ref m);
    }

    void Verifier()
    {
        if (alerte != null && !alerte.IsDisposed) return;
        IntPtr h = Win32.GetForegroundWindow();
        if (h == IntPtr.Zero) return;
        string nom = Detecteur.NomProcessus(h);
        if (Array.IndexOf(Program.Navigateurs, nom) < 0) return;
        string titre = Detecteur.Titre(h);
        if (ignores.Contains(h.ToInt64() + "|" + titre)) return;
        if (Detecteur.TitreSuspect(titre, Detecteur.EstPleinEcran(h))) Alerter(h, titre);
    }

    void Alerter(IntPtr h, string titre)
    {
        if (alerte != null && !alerte.IsDisposed) return;
        string cle = h.ToInt64() + "|" + titre;
        alerte = new AlerteArnaque(h);
        alerte.FormClosed += (s, e) =>
        {
            if (alerte.Choix == ChoixAlerte.Fermer) Program.LancerUrgence();
            else if (h != IntPtr.Zero) ignores.Add(cle);
            alerte = null;
        };
        alerte.Show();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Win32.UnregisterHotKey(Handle, IdTouche);
        icone.Visible = false;
        icone.Dispose();
        base.OnFormClosed(e);
    }
}

enum ChoixAlerte { Aucun, Fermer, Ignorer }

class AlerteArnaque : Form
{
    static readonly Color Rouge = Color.FromArgb(190, 20, 30);
    public ChoixAlerte Choix = ChoixAlerte.Aucun;

    public AlerteArnaque(IntPtr fenetreSuspecte)
    {
        Text = "Bouclier Anti-Arnaque";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        BackColor = Color.White;
        TopMost = true;
        ShowInTaskbar = true;
        KeyPreview = true;
        Size = new Size(980, 520);
        StartPosition = FormStartPosition.Manual;
        Rectangle ecran = fenetreSuspecte != IntPtr.Zero && Win32.IsWindow(fenetreSuspecte)
            ? Screen.FromHandle(fenetreSuspecte).WorkingArea : Screen.PrimaryScreen.WorkingArea;
        Location = new Point(ecran.Left + (ecran.Width - Width) / 2, ecran.Top + (ecran.Height - Height) / 2);

        var ignorer = new Button
        {
            Dock = DockStyle.Bottom, Height = 50,
            Text = "Non, tout va bien (ce n'est pas une arnaque)",
            Font = new Font("Segoe UI", 12f),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(240, 240, 240), Cursor = Cursors.Hand
        };
        ignorer.FlatAppearance.BorderSize = 0;
        ignorer.Click += (s, e) => { Choix = ChoixAlerte.Ignorer; Close(); };

        var fermer = new Button
        {
            Dock = DockStyle.Bottom, Height = 110,
            Text = "Fermer l'arnaque maintenant",
            Font = new Font("Segoe UI", 26f, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat, BackColor = Rouge, ForeColor = Color.White, Cursor = Cursors.Hand
        };
        fermer.FlatAppearance.BorderSize = 0;
        fermer.Click += (s, e) => { Choix = ChoixAlerte.Fermer; Close(); };

        Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 17f),
            Padding = new Padding(40, 20, 40, 10),
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "Cette page fait croire que votre ordinateur a un problème.\r\n" +
                   "C'est presque sûrement une ARNAQUE : votre ordinateur va bien.\r\n\r\n" +
                   "N'appelez aucun numéro. Ne tapez aucun code.\r\n" +
                   "Cliquez sur le bouton rouge ci-dessous."
        });
        Controls.Add(fermer);
        Controls.Add(ignorer);
        Controls.Add(new Label
        {
            Dock = DockStyle.Top, Height = 90,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 28f, FontStyle.Bold),
            BackColor = Rouge, ForeColor = Color.White,
            Text = "⚠  Attention : arnaque probable"
        });

        AcceptButton = fermer; // Entrée = fermer l'arnaque
        Shown += (s, e) =>
        {
            SystemSounds.Exclamation.Play();
            Win32.ForcerPremierPlan(this);
            fermer.Focus();
        };
    }
}
