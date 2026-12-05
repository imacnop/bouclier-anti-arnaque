# Bouclier Anti-Arnaque

Un petit programme gratuit pour Windows qui protège les personnes peu à l'aise avec l'ordinateur
contre les **fausses alertes** du type « Votre ordinateur est bloqué, appelez le support Microsoft ».

## Installer (2 minutes)

1. Téléchargez **`BouclierAntiArnaque.exe`** dans la [dernière version](../../releases/latest).
2. Double-cliquez dessus.
3. (Facultatif) Écrivez le prénom et le téléphone d'un proche à appeler en cas de doute.
4. Cliquez sur **« Installer la protection »**. C'est tout.

> Si Windows affiche « Windows a protégé votre ordinateur » : cliquez sur
> « Informations complémentaires », puis « Exécuter quand même ».

## Ce qu'il fait

- **Surveillance automatique** : si une page Internet ressemble à une fausse alerte,
  une fenêtre rouge « Attention : arnaque probable » apparaît, avec un gros bouton
  **« Fermer l'arnaque maintenant »**. Rien n'est fermé sans que la personne clique.
- **Panneau STOP sur le Bureau** (ou touche **Ctrl+Alt+A**) : ferme Internet d'un coup,
  empêche l'arnaque de revenir, et affiche un message rassurant
  (avec Card Stop : 078 170 170 et le proche à appeler).
- Démarre tout seul avec Windows. Aucune donnée n'est envoyée nulle part.

Pour retirer la protection : clic droit sur le panneau STOP près de l'horloge,
puis « Désactiver la protection ».

## Pour les curieux

- Code en C# (fichiers `Program.cs`, `Veille.cs`, `Installation.cs`), compilé avec le
  compilateur intégré à Windows : `build.ps1` (clic droit, « Exécuter avec PowerShell »).
- La détection lit seulement le **titre** de la fenêtre au premier plan (mots typiques
  des arnaques, numéro de téléphone, plein écran). Une arnaque au titre anodin ne sera pas
  repérée : le panneau STOP reste alors la solution.
- Essais : `BouclierAntiArnaque.exe /demo` (message, sans rien fermer),
  `/test-alerte` (alerte rouge), `page-test-fausse-arnaque.html` (fausse alerte inoffensive,
  à ouvrir en plein écran avec F11 pendant que la surveillance tourne), `/desinstaller`.

Licence MIT.
