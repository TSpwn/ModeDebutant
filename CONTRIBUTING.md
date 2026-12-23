# Contributing / Contribuer

**A problem or an idea?** Open an [issue](https://github.com/TSpwn/ModeDebutant/issues/new/choose), in English or French.
The most useful feedback today: how a real night went, with which mount and camera.

**A better translation?** English texts are in the `Anglais*.cs` files, next to their French original. Pull requests welcome.

**Code**
- .NET 8 SDK (and .NET 10 for the N.I.N.A. 3.3 edition). Code, comments and texts are written in French.
- Build without installing: `dotnet build -c Release -p:DeployToNina=false`. Without that option, the build
  copies the plugin into N.I.N.A. (close it first).
- Tests: `dotnet test Tests -p:DeployToNina=false`. No telescope needed: the mount is simulated.
- Anything that moves the mount needs a test for the case where the mount refuses to obey.
- Technical notes: [English, short](DEVELOPERS.md), [French, complete](DEVELOPPEURS.md).

---

**Un problème ou une idée ?** Ouvrez une [fiche](https://github.com/TSpwn/ModeDebutant/issues/new/choose), en français ou en anglais.
Le retour le plus utile aujourd'hui : comment s'est passée une vraie nuit, avec quelle monture et quelle caméra.
