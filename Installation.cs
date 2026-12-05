// Fenêtre d'installation : une phrase, deux cases facultatives, un gros bouton.
using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

class FenetreInstallation : Form
{
    static readonly Color Vert = Color.FromArgb(22, 128, 61);

    readonly Label message;
    readonly Panel cases;
    readonly Button bouton;
    readonly TextBox prenom, numero;
    bool fini;

    public FenetreInstallation()
    {
        Text = "Bouclier Anti-Arnaque";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = Color.White;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(860, 600);

        message = new Label
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 18f),
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(30, 10, 30, 0),
            Text = "Protège cet ordinateur contre les fausses alertes\r\n" +
                   "« Votre ordinateur est bloqué, appelez ce numéro ».\r\n\r\n" +
                   "Il suffit de cliquer sur le bouton vert."
        };

        // Proche à appeler (facultatif)
        cases = new Panel { Dock = DockStyle.Bottom, Height = 150, Padding = new Padding(60, 0, 60, 10) };
        var titreCases = new Label
        {
            Dock = DockStyle.Top, Height = 40,
            Font = new Font("Segoe UI", 13f),
            ForeColor = Color.FromArgb(90, 90, 90),
            Text = "Facultatif : un proche à appeler en cas de doute"
        };
        prenom = CreerCase();
        numero = CreerCase();
        var ligne = new TableLayoutPanel { Dock = DockStyle.Top, Height = 90, ColumnCount = 2, RowCount = 2 };
        ligne.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        ligne.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        ligne.Controls.Add(Etiquette("Prénom"), 0, 0);
        ligne.Controls.Add(Etiquette("Téléphone"), 1, 0);
        ligne.Controls.Add(prenom, 0, 1);
        ligne.Controls.Add(numero, 1, 1);
        cases.Controls.Add(ligne);
        cases.Controls.Add(titreCases);
        PreRemplir();

        bouton = new Button
        {
            Dock = DockStyle.Bottom, Height = 100,
            Text = "Installer la protection",
            Font = new Font("Segoe UI", 24f, FontStyle.Bold),
            BackColor = Vert, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand
        };
        bouton.FlatAppearance.BorderSize = 0;
        bouton.Click += (s, e) => { if (fini) Close(); else Installer(); };

        Controls.Add(message);
        Controls.Add(cases);
        Controls.Add(bouton);
        Controls.Add(new Label
        {
            Dock = DockStyle.Top, Height = 100,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 30f, FontStyle.Bold),
            BackColor = Vert, ForeColor = Color.White,
            Text = "Bouclier Anti-Arnaque"
        });
        AcceptButton = bouton;
    }

    static Label Etiquette(string t)
    {
        return new Label { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 12f), Text = t, TextAlign = ContentAlignment.BottomLeft };
    }

    static TextBox CreerCase()
    {
        return new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 16f), Margin = new Padding(0, 3, 12, 3) };
    }

    // Réinstallation : on retrouve le proche déjà enregistré.
    void PreRemplir()
    {
        string c = Program.LireContact();
        if (c == null) return;
        Match m = Regex.Match(c, @"^Appelez (.+) au (.+)$");
        if (m.Success) { prenom.Text = m.Groups[1].Value; numero.Text = m.Groups[2].Value; }
        else numero.Text = c;
    }

    void Installer()
    {
        string p = prenom.Text.Trim(), n = numero.Text.Trim();
        string contact = null;
        if (n.Length > 0) contact = p.Length > 0 ? "Appelez " + p + " au " + n : "Appelez le " + n;

        bouton.Enabled = false;
        Cursor = Cursors.WaitCursor;
        try
        {
            Program.Installer(contact);
            fini = true;
            cases.Visible = false;
            message.Text = "✔  C'est installé !\r\n\r\n" +
                           "Si un jour une fausse alerte apparaît,\r\n" +
                           "une fenêtre rouge vous préviendra.\r\n\r\n" +
                           "Vous pouvez aussi cliquer sur le panneau STOP\r\nsur le Bureau.";
            message.ForeColor = Vert;
            bouton.Text = "Terminé";
        }
        catch (Exception ex)
        {
            message.Text = "L'installation n'a pas marché.\r\n\r\n" + ex.Message;
            message.ForeColor = Color.FromArgb(190, 20, 30);
        }
        finally
        {
            bouton.Enabled = true;
            Cursor = Cursors.Default;
        }
    }
}
