HEAT SOUNDTRACK  v1.0.1
Tes propres chansons dans Need for Speed Heat — sous forme de nouveaux titres, à côté de ceux du jeu.
Outil gratuit fait par des fans : Kitivski + Claude. SANS lien avec Electronic Arts ou Ghost Games.

English — README.txt à côté du programme.
Traductions faites par IA (Claude).

=====================================================================
NOUVEAUTÉS DE 1.0.1
  - Mode "Compatible UNITE" : marche avec le Frosty Mod Manager 1.0.6.x officiel,
    celui de UNITE Heat — voir "UNITE ET FROSTY 1.0.6.x OFFICIEL" plus bas.
  - Intro au démarrage ; "Réglages" en haut à droite : langue, animations, intro, dossiers, navigateur, aide, crédits.
  - Un panneau au-dessus de la liste : recherche, ordre, artiste, filtre, affichage. "Sélectionner" plusieurs chansons →
    "Actions sur la sélection" : où elle joue, activer / désactiver partout, "Volume et fondus…" pour toutes d'un coup, supprimer.
  - "Animations : oui / non". "Supprimer" ou "Supprimer tout" (vers la Corbeille).
    Le programme demande avant de fermer avec une chanson non enregistrée.
  - Corrigé : un emoji dans le titre d'une chanson ne casse plus le mod ; une chanson YouTube supprimée
    se retélécharge ; des fenêtres claires au lieu d'erreurs (chanson de plus de 20 min, clé Frosty cassée,
    dossier en lecture seule, lien vers une chaîne YouTube, lien Spotify, pas d'internet).
  - yt-dlp 2026.11.23. Merci à Gato Informático et MtheAX.
  Mise à jour depuis 1.0 : décompresse 1.0.1 dans un nouveau dossier, copie les dossiers "data" et "Music"
  de l'ancien, puis CRÉER LE MOD encore une fois.

CE QU'IL FAIT
  - Active/désactive les titres du jeu : garage, ville de jour, ville de nuit, courses de jour, courses de nuit.
  - Ajoute tes propres chansons (mp3, flac, wav, ogg, m4a) comme NOUVEAUX titres et coche où chacune passe.
    Les titres du jeu restent tels quels.
  - Chansons de YouTube / YT Music : lien d'une chanson, playlist ou album, plusieurs liens d'un coup ou une liste .txt.
    Si le lien est un clip, le programme prend la même chanson sur YT Music — sans les intros ni les sketchs du clip.
  - Spotify : lien d'une chanson, d'un album ou d'une playlist (jusqu'à 100 chansons par lien ; une playlist plus grande en fichier .csv via exportify.app).
    Seule la liste vient de Spotify — les chansons elles-mêmes sont téléchargées depuis YT Music.
  - Départ de course avec ta chanson : marque le drop — les plans de la cinématique et le compte à rebours 3-2-1 passent sur ta chanson, le drop tombe juste après le GO!. Le programme peut trouver le drop tout seul.
  - Sortie du garage : un drapeau sur l'onde — d'où joue la chanson quand tu sors du garage. Sans y toucher, le programme prend le passage le plus fort.
  - Volume de chaque chanson : 0–300 %, « Auto » et protection contre la saturation.
  - « Sans narrateur » : Ana, les bavardages en route et le narrateur du menu se taisent ; les cinématiques restent.
  - Profils : différentes sélections de titres, on change en un clic.
  - Crée UN seul mod pour Frosty Mod Manager. Les fichiers du jeu ne sont pas modifiés.
  - La fenêtre parle 14 langues.

CE QU'IL TE FAUT
  - Windows 10 ou 11 (Microsoft Edge est intégré — la fenêtre l'utilise).
  - Need for Speed Heat (Steam ou EA app).
  - Frosty Mod Manager, la version de HarGabt pour NFS Heat :
    https://github.com/HarGabt/FrostyToolsuite/releases
    Lance-le une fois et choisis le jeu avant d'utiliser cet outil.
    Au premier lancement, il demande la clé de chiffrement du jeu — NFS Heat Frosty Key (Nexus Mods).
    https://www.nexusmods.com/needforspeedheat/mods/74   (NFSHEAT.key -> Frosty Mod Manager\)
    À son premier Launch (et après la suppression du dossier ModData), Frosty demande les droits d'administrateur
    pour créer des liens vers les données du jeu ("New installation detected") — c'est normal, accepte.

COMMENT L'UTILISER
  1. Décompresse TOUT le zip dans un dossier normal (Bureau, Documents, D:\Mods…),
     pas dans Program Files.
  2. Lance "Heat Soundtrack.exe".
  3. Choisis la langue, accepte les conditions. Le premier lancement lit le jeu — quelques minutes, une seule fois.
  4. + AJOUTER UNE CHANSON → choisis un fichier → coche où elle passe → Enregistrer.
     Ou ▶ DEPUIS YT MUSIC → colle un lien (chanson, playlist, album) → Télécharger.
     Toutes les chansons sont dans le dossier "Music" à côté du programme, un dossier numéroté par chanson :
     Music\1\, Music\2\… — l'ordre dans la fenêtre. + AJOUTER UNE CHANSON crée lui-même le dossier suivant.
     À la main : un nouveau dossier numéroté avec le fichier de la chanson + une image (jpg, png) pour la pochette.
     Supprime un dossier — la chanson disparaît du programme.
     Image : nom libre si c'est la seule du dossier ; plusieurs — cover.jpg l'emporte. Taille libre.
     La pochette sert seulement au programme : elle ne va ni dans le mod ni dans le jeu (Heat n'a pas de pochettes de titres).
  5. CRÉER LE MOD. Le mod apparaît dans la liste de Frosty Mod Manager.
  6. Dans Frosty Mod Manager : coche "Heat Soundtrack", désactive les autres mods de musique, appuie sur Launch.

UNITE ET FROSTY 1.0.6.x OFFICIEL
  UNITE Heat tourne sur le Frosty Mod Manager 1.0.6.x officiel. Cette version ne sait pas ajouter de nouvelles chansons à Heat,
  alors avec elle le programme active "Compatible UNITE" tout seul et crée le mod autrement :
  - chacune de tes chansons prend la place d'un titre du jeu — le compteur sous l'interrupteur montre combien il en reste ;
  - le son des chansons est rangé à la place des répliques en conduite d'autres langues —
    ces langues se taisent en conduite (l'anglais non) ;
  - si UNITE est dans le dossier Mods de Frosty, les listes de musique sont construites dessus :
    les noms de titres et les chansons ajoutés par UNITE restent.
  Heat sur Steam : prends Frosty 1.0.6.3 — le 1.0.6.2 ne lance pas la version Steam du jeu.
  Dans Frosty Mod Manager, mets "Heat Soundtrack" SOUS UNITE (mode "List", par défaut ;
  en mode "Priority" — au-dessus). Laisse UNITE activé.
  Sans UNITE, la version de HarGabt est meilleure : les chansons s'ajoutent aux titres du jeu au lieu de les remplacer.
  Testé en jeu : Frosty Mod Manager 1.0.6.3 + UNITE Heat 3.5.

HORS LIGNE UNIQUEMENT
  Les mods sont faits pour le jeu solo. Avant de jouer en ligne, lance le jeu sans mods.
  Jouer en ligne avec des mods peut faire bannir ton compte EA.

"WINDOWS A PROTÉGÉ VOTRE ORDINATEUR" / "ÉDITEUR INCONNU"
  Le programme n'est pas signé avec un certificat payant, donc Windows SmartScreen affiche un avertissement.
  Clique sur "Informations complémentaires" → "Exécuter quand même". Le code source est dans le dossier "source".

CONTENU DU DOSSIER
  Heat Soundtrack.exe      le programme
  app\web                  la fenêtre (pages, textes en 14 langues)
  app\frosty               bibliothèques Frosty Toolsuite — lisent le jeu, écrivent le mod (GPL v3)
  app\encoder              encodeur audio EA, tiré du plugin Sound Editor de Frosty Editor
  app\yt-dlp.exe           télécharge les chansons depuis YouTube / YT Music (Unlicense)
  source\                  code source de ce programme (GPL v3)
  README\                  ce texte dans d'autres langues
  data\                    créé au premier lancement : tes réglages, chansons, images lues dans TON jeu, log
  Music\                   tes chansons, chacune dans un dossier numéroté : fichier, pochette, song.json (artiste, titre)
  THIRD-PARTY.txt          ce que nous utilisons, auteurs, licences, liens
  Aucun fichier du jeu ni d'EA n'est fourni : les fonds sont lus dans ton propre jeu.

SI QUELQUE CHOSE NE MARCHE PAS
  - Le log est dans data\log.txt (bouton "Log" dans la fenêtre).
  - Après une mise à jour du jeu : l'outil relit le jeu tout seul. Si la création du mod échoue avec
    "Le jeu a changé" — cherche une version plus récente de l'outil.
  - Pour repartir de zéro : ferme le programme et supprime le dossier "data".

SUPPRIMER
  Désactive le mod dans Frosty Mod Manager et supprime le dossier du programme.

---------------------------------------------------------------------
Need for Speed et NFS Heat sont des marques commerciales d'Electronic Arts Inc.
Cet outil n'a été ni créé, ni approuvé, ni soutenu par Electronic Arts ou Ghost Games.
Crédits et licences : THIRD-PARTY.txt et le bouton "Crédits" dans le programme.
