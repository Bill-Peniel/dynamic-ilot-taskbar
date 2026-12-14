<div align="center">

<img src="assets/ilot.png" width="112" alt="Logo d'Ilot">

# Ilot

**Une île dynamique et une barre des tâches stylisée pour Windows 11.**
Gratuit, sans abonnement, sans injection dans l'Explorateur.

[![CI](https://github.com/Bill-Peniel/dynamic-ilot-taskbar/actions/workflows/ci.yml/badge.svg)](https://github.com/Bill-Peniel/dynamic-ilot-taskbar/actions/workflows/ci.yml)

<img src="docs/encoche.png" width="212" alt="Style encoche de MacBook">

<img src="docs/compacte.png" width="177" alt="Style pilule flottante">

</div>

## Aperçu

| Accueil | Calendrier | Météo |
| :---: | :---: | :---: |
| <img src="docs/accueil.png" width="280" alt="Heure, musique en cours et minuteur"> | <img src="docs/calendrier.png" width="280" alt="Calendrier du mois"> | <img src="docs/meteo.png" width="280" alt="Météo du jour et prévisions sur cinq jours"> |
| **Étagère** | **Performances** | |
| <img src="docs/etagere.png" width="280" alt="Fichiers gardés sous la main"> | <img src="docs/performances.png" width="280" alt="Processeur, mémoire, carte graphique, disque et réseau"> | |

<img src="docs/reglages.png" width="720" alt="Fenêtre de réglages, avec un aperçu en direct de la barre">

*Images réalisées avec des données de démonstration.*

## Fonctions

**Langues** : français, anglais, espagnol, portugais (Brésil) et allemand. L'app suit celle de Windows, ou celle choisie dans
les réglages.

**L'île**
- Deux styles : pilule flottante ou encoche de MacBook, avec un fond plus ou moins transparent.
- Musique en cours avec commandes, volume, batterie, heure et minuteur.
- Notifications Windows, jeu en cours, voyants de caméra et de micro avec le nom de l'application.
- Cinq pages à faire glisser : accueil, calendrier, météo (désactivée par défaut), étagère, performances.
- L'étagère garde jusqu'à dix fichiers sous la main : les déposer sur l'île, puis les reprendre dans n'importe quelle
  fenêtre. Elle ne retient que leur emplacement et n'en donne que des copies.
- Se masque en plein écran, ou quand on secoue la souris.

**La barre des tâches**
- Réduite à ses icônes et centrée, au lieu d'occuper toute la largeur.
- Sept fonds : verre liquide, givré, dégradé, aurore, néon, uni, transparent.
- Couleurs, opacité, arrondi, bordure et animation réglables.
- Réseau, batterie, volume, heure ou date collés à la barre, au choix.
- Compatible avec le masquage automatique.

## Installation

Il faut Windows 11 en 64 bits. Télécharger `Ilot-Setup-<version>.exe` depuis la page
[Releases](https://github.com/Bill-Peniel/dynamic-ilot-taskbar/releases/latest) et le lancer. Il inclut .NET et propose
une installation pour tous les utilisateurs (droits administrateur) ou pour un seul compte.

L'installateur n'est pas signé : Windows SmartScreen peut afficher un avertissement. Pour continuer :
« Informations complémentaires », puis « Exécuter quand même ».

## Utilisation

| Geste | Effet |
| --- | --- |
| Survoler l'île | L'ouvre |
| Glisser, molette ou pavé tactile dans l'île ouverte | Change de page |
| Secouer la souris | Masque l'île, ou la réaffiche |
| Déposer des fichiers sur l'île | Les range dans l'étagère |
| Roue dentée dans l'île ouverte | Ouvre les réglages |
| Clic droit sur l'île | Réglages, quitter |
| Souris dans le coin inférieur droit de l'écran | Affiche l'heure et les icônes système d'origine |
| Relancer `Ilot.exe` | Ouvre les réglages |

| Commande | Effet |
| --- | --- |
| `Ilot.exe --settings` | Démarre et ouvre les réglages |
| `Ilot.exe --quit` | Ferme l'instance en cours et restaure la barre |
| `Ilot.exe --restore` | Répare la barre si l'app a été tuée de force |

Les réglages et le journal sont dans `%APPDATA%\Ilot`. Ilot n'utilise Internet que pour la
météo : si vous l'activez, il envoie le nom de votre ville, puis ses coordonnées, à [Open-Meteo](https://open-meteo.com/)
(données sous licence CC BY 4.0).

## Limites

- Seul l'écran principal est géré.
- Le gris de la barre Windows ne peut pas être retiré, seulement rendu translucide, avec ses icônes.
- Windows refuse de déplacer la barre : ses icônes restent centrées, celles d'Ilot s'ajoutent sur les côtés.
- L'app s'appuie sur la structure interne de la barre des tâches : une mise à jour de Windows peut la perturber.
  Après 20 échecs d'affilée, la barre normale est rendue.

## Développement

Il faut le [SDK .NET 10](https://dotnet.microsoft.com/download) et, pour l'installateur,
[Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet build Ilot.csproj -c Release    # fermer Ilot avant : Ilot.exe --quit
dotnet test tests/Ilot.Tests
powershell -ExecutionPolicy Bypass -File build-setup.ps1
```

Le dernier script crée `dist\Ilot-Setup-<version>.exe` ; la version vient de `Ilot.csproj`.
Installation silencieuse : `/VERYSILENT /ALLUSERS` ou `/VERYSILENT /CURRENTUSER`.

### Intégration et déploiement continus

À chaque envoi sur `main` et à chaque pull request, GitHub Actions compile, lance les tests, crée l'installateur, puis
l'installe et le désinstalle. L'installateur reste téléchargeable 14 jours depuis l'onglet Actions.

Pour publier une version, changer `<Version>` dans `Ilot.csproj`, décrire les nouveautés dans
[CHANGELOG.md](CHANGELOG.md), faire un commit, puis :

```powershell
git tag v1.2.0
git push origin main v1.2.0
```

Les mêmes vérifications tournent, puis la release est créée avec l'installateur. Sa description reprend la
partie de `CHANGELOG.md` sur cette version. Si cette partie manque, ou si le tag ne correspond pas à `Ilot.csproj`,
rien n'est publié.

### Organisation

| Emplacement | Rôle |
| --- | --- |
| `Program.cs` | Démarrage, instance unique, liaison des objets |
| `Core/` | Logique pure, sans appel à Windows : minuteur, batterie, étagère, météo, géométrie de la barre |
| `Services/` | Accès à Windows : musique, volume, notifications, jeux, performances, secousse, caméra et micro, météo |
| `IslandWindow*`, `IslandSurface.cs` | L'île et sa forme |
| `Pages/` | Les pages de l'île |
| `TaskbarStyler.cs`, `BarWidgets.cs`, `BackdropWindow.cs` | La barre, les icônes ajoutées, le fond |
| `Settings.cs`, `SettingsStore.cs` | Réglages et leur fichier |
| `SettingsUi/` | Fenêtre de réglages : rubriques, lignes, aperçus |
| `Lang.cs`, `Languages/` | Traductions |
| `tests/` | Tests automatisés (xUnit) |
| `assets/make_icon.py` | Génère le logo (Python et Pillow) |

L'application n'a aucune dépendance externe ; seuls les tests utilisent des paquets NuGet.

### Comment la barre est stylisée

La vraie barre est découpée (`SetWindowRgn`) et rendue translucide (`SetLayeredWindowAttributes`).
Deux fenêtres, que la souris traverse, la complètent :

- `BarWidgets`, visible par des trous découpés sur les côtés : les icônes d'Ilot. Windows interdit de placer une
  fenêtre dans la barre ou au-dessus. Un fragment de barre reste sous le curseur, sinon le masquage automatique se
  déclenche.
- `BackdropWindow`, derrière : le fond, dessiné avec `Windows.UI.Composition`.

La position des icônes vient de UI Automation.

Pendant que la barre masquée glisse à l'écran, l'Explorateur ne répond plus et tout appel sur sa fenêtre bloque.
La découpe et l'opacité sont donc préparées avant, dès que la souris touche le bas de l'écran.

Les textes sont écrits en français dans le code, via `T("…")`, et traduits dans `Languages/<code>.json`. Un test vérifie
qu'aucune traduction ne manque. Pour ajouter une langue : un fichier JSON et une ligne dans `Lang.Languages`.

Pour ajouter une page à l'île : une classe `IIslandPage`, à inscrire dans `IslandWindow.InitPages`.

Pour ajouter un fond : une valeur dans `BarStyle`, un cas dans `Pill.Build`, une vignette dans
`Previews.Strip` et `SettingsWindow.BarPage`.

## Licence

[MIT](LICENSE)
