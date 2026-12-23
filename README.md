# Fawzi Translate

Traducteur vocal Windows en français pour l’anglais, le néerlandais et l’arabe.
La transcription et la traduction fonctionnent localement. Le panneau IA facultatif
communique avec un modèle Ollama installé sur le PC.

## Installation

Télécharger `Fawzi-Translate-Setup.exe` dans les [versions](https://github.com/fawzitabarrant-eng/fawzi-translate/releases/latest).
Installer puis ouvrir **Fawzi Translate Auto**. Sélectionner la sortie audio utilisée
par WhatsApp ou YouTube et démarrer. La capture reçoit tous les sons de cette sortie.
Le texte traduit apparaît en continu. L’installateur est volumineux car il inclut les modèles.

Au démarrage, l’application vérifie la dernière version GitHub. Si une version
supérieure est disponible, elle télécharge l’installateur, vérifie son empreinte
SHA-256 fournie par GitHub et l’installe avant de redémarrer. Une absence de réseau
n’empêche pas l’utilisation de la version installée. Les versions doivent porter un
tag `vMAJEUR.MINEUR.CORRECTIF` et contenir l’asset nommé
`Fawzi-Translate-Setup.exe`. Protéger l’accès en écriture au dépôt.

## Sources et compilation

Python 3.11 64 bits, .NET Framework 4 et NSIS 3 sont nécessaires. Installer les
dépendances de `requirements.txt` dans le runtime Python embarqué dans `stage12/runtime`.
Les modèles Whisper et OPUS doivent être placés dans `stage12/models`.
Le fichier `launcher_update.cs` se compile en application Windows avec les références
`System.Windows.Forms.dll` et `System.Web.Extensions.dll`. Placer l’exécutable
nommé `Fawzi Translate.exe` dans `stage12`, avec `app.py`, `index.html`
et `Lisez-moi.txt`. Compiler ensuite `setup.nsi` avec NSIS.

Les modèles de traduction directe proviennent de Helsinki-NLP/opus-mt-{en,nl,ar}-fr
convertis en CTranslate2 INT8. Pour chaque langue, placer `source.spm`,
`target.spm` et le dossier `model` converti dans `models/direct/<langue>`.
Le modèle vocal est Systran/faster-whisper-small dans `models/whisper-small`.
Les licences des modèles et bibliothèques s’appliquent séparément.

La traduction automatique et la reconnaissance peuvent se tromper, notamment
avec l’arabe dialectal, le bruit et les noms propres. Prévenir les interlocuteurs
avant de lancer une transcription.
