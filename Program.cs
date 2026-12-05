// Bouclier Anti-Arnaque : bouton d'urgence contre les fausses alertes « support Microsoft ».
// Compilé avec le csc intégré à Windows (.NET Framework 4, C# 5) : voir build.ps1.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Bouclier Anti-Arnaque")]
[assembly: AssemblyProduct("Bouclier Anti-Arnaque")]
[assembly: AssemblyVersion("1.0.0.0")]

static class Program
{
    public static readonly string[] Navigateurs = { "msedge", "chrome", "firefox", "brave", "opera", "vivaldi", "iexplore" };

    const string CleDemarrage = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string NomDemarrage = "BouclierAntiArnaque";
    static Mutex verrou; // garde le mutex vivant pendant toute l'exécution

    public static readonly string DossierInstall = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BouclierAntiArnaque");

    public static readonly string Raccourci = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "STOP ARNAQUE.lnk");

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "";

        if (mode == "/veille")
        {
            if (!PrendreVerrou("Veille")) return; // déjà en veille
            Application.Run(new Veille());
            return;
        }
        if (mode == "/desinstaller") { Desinstaller(); return; }
        if (mode == "/test-alerte") { Application.Run(new AlerteArnaque(IntPtr.Zero)); return; }

        // Double-clic sur le fichier téléchargé (pas encore dans le dossier d'installation) : installer.
        // Seul le programme installé (raccourci STOP, Ctrl+Alt+A, veille) ferme les navigateurs.
        if (mode == "" && !EstInstalleIci())
        {
            Application.Run(new FenetreInstallation());
            return;
        }

        // Un seul écran d'urgence à la fois (raccourci + veille peuvent se déclencher ensemble).
        if (!PrendreVerrou("Urgence")) return;

        bool demo = mode == "/demo";
        if (!demo)
        {
            FermerNavigateurs();
            try { NettoyerSessions(); } catch { }
        }
        Application.Run(new FenetreRassurante(demo));
    }

    static bool PrendreVerrou(string nom)
    {
        bool nouveau;
        verrou = new Mutex(true, @"Local\BouclierAntiArnaque_" + nom, out nouveau);
        return nouveau;
    }

    // ---------- 1. Fermer les navigateurs ----------
    static void FermerNavigateurs()
    {
        for (int passe = 0; passe < 3; passe++) // Edge/Chrome relancent parfois des processus
        {
            foreach (string nom in Navigateurs)
            {
                foreach (Process p in Process.GetProcessesByName(nom))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }
            }
            Thread.Sleep(400);
        }
    }

    // ---------- 2. Empêcher la restauration des onglets ----------
    static void NettoyerSessions()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        string[] basesChromium = {
            Path.Combine(local, @"Microsoft\Edge\User Data"),
            Path.Combine(local, @"Google\Chrome\User Data"),
            Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data"),
            Path.Combine(local, @"Vivaldi\User Data"),
        };
        foreach (string b in basesChromium)
        {
            if (!Directory.Exists(b)) continue;
            foreach (string profil in Directory.GetDirectories(b))
                NettoyerProfilChromium(profil);
        }
        NettoyerProfilChromium(Path.Combine(roaming, @"Opera Software\Opera Stable"));
        NettoyerProfilChromium(Path.Combine(roaming, @"Opera Software\Opera GX Stable"));

        string ff = Path.Combine(roaming, @"Mozilla\Firefox\Profiles");
        if (Directory.Exists(ff))
        {
            foreach (string profil in Directory.GetDirectories(ff))
            {
                Supprimer(Path.Combine(profil, "sessionstore.jsonlz4"));
                ViderDossier(Path.Combine(profil, "sessionstore-backups"));
            }
        }
    }

    static void NettoyerProfilChromium(string profil)
    {
        if (!Directory.Exists(profil)) return;
        ViderDossier(Path.Combine(profil, "Sessions"));
        foreach (string f in new[] { "Current Session", "Current Tabs", "Last Session", "Last Tabs" })
            Supprimer(Path.Combine(profil, f));

        // Évite la bulle « Restaurer les pages » après la fermeture forcée.
        string prefs = Path.Combine(profil, "Preferences");
        if (File.Exists(prefs))
        {
            try
            {
                string txt = File.ReadAllText(prefs, Encoding.UTF8);
                string nouv = txt.Replace("\"exit_type\":\"Crashed\"", "\"exit_type\":\"Normal\"")
                                 .Replace("\"exited_cleanly\":false", "\"exited_cleanly\":true");
                if (nouv != txt) File.WriteAllText(prefs, nouv, new UTF8Encoding(false));
            }
            catch { }
        }
    }

    static void ViderDossier(string d)
    {
        if (!Directory.Exists(d)) return;
        foreach (string f in Directory.GetFiles(d)) Supprimer(f);
    }

    static void Supprimer(string f)
    {
        try { if (File.Exists(f)) File.Delete(f); } catch { }
    }

    // ---------- 3. Installation du raccourci d'urgence ----------
    public static bool EstInstalleIci()
    {
        return string.Equals(Path.GetDirectoryName(Path.GetFullPath(Application.ExecutablePath)).TrimEnd('\\'),
            Path.GetFullPath(DossierInstall).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }

    // contact : texte affiché après « Besoin d'aide ? », ou null pour garder l'actuel.
    public static void Installer(string contact)
    {
        Directory.CreateDirectory(DossierInstall);
        string source = Application.ExecutablePath;
        string exe = Path.Combine(DossierInstall, "BouclierAntiArnaque.exe");
        if (!EstInstalleIci())
        {
            ArreterVeille(); // sinon l'ancien .exe en veille est verrouillé
            File.Copy(source, exe, true);
        }
        string fichierContact = Path.Combine(DossierInstall, "contact.txt");
        if (!string.IsNullOrEmpty(contact)) File.WriteAllText(fichierContact, contact, new UTF8Encoding(false));
        else if (File.Exists(fichierContact)) File.Delete(fichierContact);

        Type t = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(t);
        object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Raccourci });
        Type lt = lnk.GetType();
        lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { exe });
        lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { DossierInstall });
        lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk,
            new object[] { "Fausse alerte, arnaque au téléphone ? Cliquez ici (ou Ctrl+Alt+A)." });
        lt.InvokeMember("Hotkey", BindingFlags.SetProperty, null, lnk, new object[] { "CTRL+ALT+A" });
        lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { exe + ",0" });
        lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);

        // Veille automatique : démarre avec Windows, et tout de suite.
        using (var cle = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(CleDemarrage))
            cle.SetValue(NomDemarrage, "\"" + exe + "\" /veille");
        Process.Start(exe, "/veille");
    }

    public static void Desinstaller()
    {
        using (var cle = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(CleDemarrage, true))
            if (cle != null) cle.DeleteValue(NomDemarrage, false);
        try { if (File.Exists(Raccourci)) File.Delete(Raccourci); } catch { }
        ArreterVeille();
        MessageBox.Show("La protection anti-arnaque a été désactivée et le raccourci retiré.",
            "Bouclier Anti-Arnaque", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    static void ArreterVeille()
    {
        int moi = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcessesByName("BouclierAntiArnaque"))
        {
            if (p.Id == moi) continue;
            try
            {
                // On n'arrête que les processus en veille (ceux sans fenêtre d'urgence ouverte).
                if (p.MainWindowHandle == IntPtr.Zero) { p.Kill(); p.WaitForExit(2000); }
            }
            catch { }
        }
    }

    public static void LancerUrgence()
    {
        try { Process.Start(Application.ExecutablePath); } catch { }
    }

    public static string LireContact()
    {
        foreach (string d in new[] { Path.GetDirectoryName(Application.ExecutablePath), DossierInstall })
        {
            string f = Path.Combine(d, "contact.txt");
            try
            {
                if (File.Exists(f))
                {
                    string c = File.ReadAllText(f, Encoding.UTF8).Trim();
                    if (c.Length > 0) return c;
                }
            }
            catch { }
        }
        return null;
    }
}

class FenetreRassurante : Form
{
    static readonly Color Vert = Color.FromArgb(22, 128, 61);
    static readonly Color Bleu = Color.FromArgb(232, 240, 254);

    public FenetreRassurante(bool demo)
    {
        Text = "Bouclier Anti-Arnaque";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        BackColor = Color.White;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1000, 760);
        MinimumSize = new Size(800, 600);
        WindowState = FormWindowState.Maximized;
        TopMost = true;
        KeyPreview = true;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape) Close(); };

        // Corps (ajouté en premier pour qu'il prenne la place restante)
        var corps = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 24f),
            ForeColor = Color.FromArgb(30, 30, 30),
            Padding = new Padding(60, 25, 60, 10),
            Text =
                (demo ? "(Démonstration : rien n'a été fermé.)\r\n\r\n" : "") +
                "C'était une ARNAQUE. Votre ordinateur va bien.\r\n" +
                "Internet a été fermé.\r\n\r\n" +
                "N'appelez jamais le numéro affiché.\r\n" +
                "Ne donnez jamais vos codes bancaires.\r\n\r\n" +
                "Vous avez déjà appelé ou donné vos codes ?\r\n" +
                "Appelez Card Stop : 078 170 170"
        };
        Controls.Add(corps);
        // Centrer le bloc de texte sur les grands écrans.
        Resize += (s, e) =>
        {
            int largeurTexte = TextRenderer.MeasureText(corps.Text, corps.Font).Width;
            int marge = Math.Max(60, (ClientSize.Width - largeurTexte) / 2);
            corps.Padding = new Padding(marge, 25, 60, 10);
        };

        var bouton = new Button
        {
            Dock = DockStyle.Bottom,
            Height = 100,
            Text = "J'ai compris",
            Font = new Font("Segoe UI", 24f, FontStyle.Bold),
            BackColor = Vert,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        bouton.FlatAppearance.BorderSize = 0;
        bouton.Click += (s, e) => Close();

        string contact = Program.LireContact();
        if (contact != null)
        {
            Controls.Add(new Label
            {
                Dock = DockStyle.Bottom,
                Height = 80,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                BackColor = Bleu,
                ForeColor = Color.FromArgb(20, 60, 140),
                Text = "Besoin d'aide ?  " + contact
            });
        }
        Controls.Add(bouton); // ajouté en dernier : tout en bas

        Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 120,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 34f, FontStyle.Bold),
            BackColor = Vert,
            ForeColor = Color.White,
            Text = "✔  Vous êtes en sécurité"
        });
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate(); // passer devant tout le reste
    }
}
