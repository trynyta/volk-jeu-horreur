# Connecter Claude à Unity

Il existe deux façons de faire. Elles sont complémentaires.

| | Plugin Unity pour Claude | Unity MCP |
|---|---|---|
| Ce que ça apporte | Les connaissances de Unity (29 compétences : NavMesh, URP, interface...) et la ligne de commande Unity | Le contrôle **en direct** de l'éditeur : lire la console, créer des objets, modifier la scène (comme avec Blender) |
| Où ça s'installe | Dans l'app Claude | Dans ton projet Unity |
| Coût | Gratuit à installer | Peut demander un **essai ou abonnement Unity AI** et un projet lié à **Unity Cloud** : vérifie avant |

Pour que je voie et modifie ta scène pendant que tu travailles, c'est **Unity MCP** qu'il faut.

---

## A. Le plugin Unity (le plus simple)

Dans l'app Claude :
1. Ouvre la section **Plugins**, puis clique sur **Browse** et cherche **Unity**.
2. Clique sur **Install**.
3. Si tu ne le trouves pas : **Add > Add marketplace**, colle
   `https://github.com/Unity-Technologies/unity-agent-plugin`, clique sur **Sync**, puis sur **Install**.

**Pour vérifier :** dans une nouvelle conversation, tape `/unity:`. La liste des compétences Unity doit apparaître.

Pour que ces compétences puissent agir sur ton projet, il faut aussi :
1. installer la **Unity CLI** (voir la page officielle « Use Unity CLI » de Unity) ;
2. dans un terminal, depuis le dossier `E:\jeu horeur\My project`, lancer `unity pipeline install` ;
3. laisser Unity ouvert, puis lancer `unity status` pour vérifier la connexion.

---

## B. Unity MCP (contrôle en direct de l'éditeur)

### 1. Dans Unity
1. **Window > Package Manager**, puis le bouton **+ > Install package by name...**, tape `com.unity.ai.assistant`, puis **Install**.
2. **Edit > Project Settings > AI > Unity MCP**.
3. Vérifie que **Unity Bridge** est sur **Running** (vert). Sinon, clique sur **Start**.
4. Dans **Integrations**, choisis **Claude Code**, puis clique sur **Configure**.

### 2. Si la configuration automatique ne marche pas
Dans un terminal PowerShell :

```powershell
claude mcp add unity --scope user -- "$env:USERPROFILE\.unity\relay\relay_win.exe" --mcp
```

### 3. Autoriser la connexion
Ouvre une **nouvelle conversation** dans l'app Claude. À la première connexion, Unity affiche **Pending Connections** dans
**Edit > Project Settings > AI > Unity MCP**. Clique sur **Accept**.

### 4. Vérifier
- Dans Unity, ton client apparaît dans **Connected Clients**.
- Demande-moi par exemple : *« Lis la console Unity et résume les erreurs »*.

---

## Si ça ne marche pas
- Plugin introuvable : ajoute d'abord la marketplace (étape A.3), puis réessaie.
- Compétences absentes : ouvre une nouvelle conversation.
- Unity MCP sur **Stopped** : clique sur **Start**, ou redémarre Unity.

Sources :
- [Unity : plugin officiel pour Claude Code](https://unity.com/blog/unity-plugin-for-claude-code)
- [Unity : installer le plugin dans Claude Code](https://docs.unity.com/en-us/ai/unity-plugin/claude-code)
- [Unity : démarrer avec Unity MCP](https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.6/manual/integration/unity-mcp-get-started.html)
- [Unity : bien démarrer avec MCP (blog)](https://unity.com/blog/unity-ai-mcp-how-to-get-started)
