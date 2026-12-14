# Ilot

Île dynamique et barre des tâches stylisée pour Windows 11. C# / WPF, .NET 10, aucune dépendance externe.

## Utilisation

- Survoler l'île : heure, musique, jeu en cours, minuteur, batterie.
- Dans l'île ouverte, glisser, tourner la molette ou balayer le pavé tactile : calendrier, puis performances.
- Secouer la souris : masque l'île, ou la réaffiche.
- Clic droit sur l'île : réglages, quitter.
- Relancer `Ilot.exe` quand il tourne déjà : ouvre les réglages.
- Coin inférieur droit de l'écran : fait apparaître l'heure et les icônes système.

| Commande | Effet |
| --- | --- |
| `Ilot.exe --settings` | Démarre et ouvre les réglages |
| `Ilot.exe --quit` | Ferme l'instance en cours et restaure la barre |
| `Ilot.exe --restore` | Répare la barre si l'app a été tuée de force |

Réglages et journal : `%APPDATA%\Ilot`.

## Compiler

    Ilot.exe --quit
    dotnet build -c Release

## Créer l'installateur

    powershell -ExecutionPolicy Bypass -File build-setup.ps1

Produit `dist\Ilot-Setup-<version>.exe` (la version vient de `Ilot.csproj`), .NET inclus. Demande Inno Setup 6.
Installation pour tous les utilisateurs par défaut, ou pour un seul compte sans droits admin.
Installation silencieuse : `/VERYSILENT /ALLUSERS` ou `/VERYSILENT /CURRENTUSER`.

Le logo se modifie dans `assets\make_icon.py`.

## Barre des tâches

Pas d'injection dans l'Explorateur : la vraie barre est découpée (`SetWindowRgn`) et rendue translucide
(`SetLayeredWindowAttributes`). Deux fenêtres la complètent, que la souris traverse :

- `BarWidgets`, visible par des trous découpés sur les côtés de la barre : nos icônes (réseau, batterie, heure...).
  Windows interdit de placer une fenêtre dans la barre ou au-dessus. Un fragment de barre reste sous le curseur,
  sinon le masquage automatique se déclenche.
- `BackdropWindow`, derrière : le fond, dessiné avec `Windows.UI.Composition` (vrai flou, animations gérées par DWM).
  Pour ajouter un style : une valeur dans `BarStyle`, un cas dans `Pill.Build`, une vignette dans `StylePicker`.

La position des icônes vient de UI Automation.

Masquage automatique : pendant que la barre glisse à l'écran, l'Explorateur ne répond plus et tout appel sur sa
fenêtre bloque. La découpe et l'opacité sont donc préparées avant, dès que la souris touche le bas de l'écran.

Limites :

- Le gris de la barre Windows ne peut pas être retiré, seulement rendu translucide, avec ses icônes.
- Windows refuse de déplacer la barre : ses icônes restent centrées, les nôtres s'ajoutent sur le côté.
- Seul l'écran principal est géré.
