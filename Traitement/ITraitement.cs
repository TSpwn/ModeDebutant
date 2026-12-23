using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.Traitement {

    /// <summary>
    /// Ce qui transforme les photos de la nuit en UNE belle image : Siril,
    /// lancé sans fenêtre (TraitementSiril.cs).
    ///
    /// L'écran (TraitementNuit.cs) ne connaît que cette interface : les tests
    /// peuvent ainsi mettre un faux traitement à la place, sans Siril.
    /// </summary>
    public interface ITraitement {

        /// <summary>
        /// Peut-on s'en servir sur cet ordinateur ? La réponse peut demander
        /// quelques secondes : à appeler hors du fil d'interface.
        /// </summary>
        Disponibilite Verifier();

        /// <summary>
        /// Fabrique l'image. Ne lève pas d'exception : ce qui s'est mal passé
        /// est dans le résultat. L'arrêt demandé donne un résultat « Arrete ».
        /// Les photos d'origine ne doivent JAMAIS être modifiées.
        /// </summary>
        Task<ResultatTraitement> Lancer(DemandeTraitement demande, IProgress<ProgressionTraitement> progression, CancellationToken arret);
    }

    /// <summary>La réponse de <see cref="ITraitement.Verifier"/>.</summary>
    public sealed class Disponibilite {
        public bool Disponible { get; init; }
        /// <summary>Si ce n'est pas possible : pourquoi, en une phrase simple.</summary>
        public string Message { get; init; } = "";
    }

    /// <summary>Ce qu'on demande : une nuit, une cible.</summary>
    public sealed class DemandeTraitement {
        /// <summary>Le dossier de la nuit, celui qui CONTIENT « LIGHT ».</summary>
        public string DossierNuit { get; init; } = "";
        /// <summary>Le nom de la cible, tel qu'il est écrit dans les photos.</summary>
        public string Cible { get; init; } = "";
    }

    /// <summary>Où on en est.</summary>
    public sealed class ProgressionTraitement {
        public string Etape { get; init; } = "";
        /// <summary>0 à 100, ou -1 tant qu'on ne sait pas.</summary>
        public int Pourcent { get; init; } = -1;
    }

    /// <summary>Le résultat : une image et un message.</summary>
    public sealed class ResultatTraitement {
        public bool Reussi { get; init; }
        public bool Arrete { get; init; }
        /// <summary>L'image prête à partager (JPG ou PNG).</summary>
        public string Image { get; init; } = "";
        /// <summary>L'image brute assemblée, pour la retoucher soi-même.</summary>
        public string ImageLineaire { get; init; } = "";
        public string Message { get; init; } = "";
        /// <summary>Le détail technique, pour qui veut comprendre.</summary>
        public string Detail { get; init; } = "";
        public IReadOnlyList<string> Avertissements { get; init; } = Array.Empty<string>();
    }
}
