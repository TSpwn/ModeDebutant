using NINA.Core.Model;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.Trigger;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.Sequenceur {

    // ----------------------------------------------------------------------
    // Les décisions de la nuit sans surveillance, sans écran ni matériel :
    // tout ce qui est ici se teste avec de fausses photos et une fausse
    // horloge (Tests/SecuriteNuitTests.cs). Le branchement sur la vraie
    // série est dans SequenceurSecurite.cs.
    // ----------------------------------------------------------------------

    /// <summary>
    /// Ajoute une condition d'arrêt à un bloc SANS le faire recommencer.
    ///
    /// ⚠ Pour N.I.N.A., une condition ne veut pas seulement dire « arrête
    /// quand » : elle veut aussi dire « recommence tant que ». Un bloc qui n'a
    /// que « tant que la cible est assez haute » reprend donc centrage et
    /// photos depuis le début, encore et encore, jusqu'à ce qu'elle descende.
    /// Avec « une seule fois » à côté, il s'arrête au premier des deux.
    /// </summary>
    public static class PassageUnique {
        public static void Ajouter(SequenceContainer bloc, ISequenceCondition condition) {
            bloc.Add(condition);
            if (!bloc.GetConditionsSnapshot().OfType<LoopCondition>().Any()) {
                bloc.Add(new LoopCondition { Iterations = 1 });
            }
        }
    }

    /// <summary>
    /// Suit le nombre d'étoiles photo après photo et dit quand le ciel est
    /// perdu : plusieurs photos DE SUITE sans étoiles, ou presque. Une photo
    /// ratée isolée (avion, coup de vent) ne compte pas.
    /// </summary>
    public class VeilleEtoiles {
        /// <summary>La photo d'essai prise juste avant les darks montre-t-elle
        /// le ciel, donc un bouchon oublié ? Dans le noir, il reste au pire
        /// quelques pixels chauds pris pour des étoiles, et une image sombre.</summary>
        /// <param name="clarte">clarté médiane, de 0 (noir) à 1 (blanc).</param>
        public static bool TubeDecouvert(int etoiles, double clarte) => etoiles >= 15 || clarte > 0.15;

        /// <summary>Photos vides d'affilée avant de conclure.</summary>
        public const int PhotosAvantAlerte = 3;

        // Moins du quart des étoiles habituelles : ce n'est plus un voile
        private const double PartPerdue = 0.25;
        // Au moins la moitié : on peut repartir
        private const double PartRevenue = 0.5;
        // Il faut avoir vu un vrai ciel avant de pouvoir dire qu'il a disparu
        private const int PhotosDeRepere = 3;
        private const int EtoilesDeRepere = 8;

        // Cinq photos noires dès le départ : ce n'est pas le hasard
        private const int PhotosNoiresAuDepart = 5;
        // Le bruit fait parfois croire à une ou deux étoiles
        private const int EtoilesDeBruit = 2;

        // Les photos arrivent sur un fil, la pause interroge depuis un autre :
        // chacun son tour, sinon la liste peut casser en pleine lecture
        private readonly object verrou = new object();
        private readonly List<int> bonnes = new List<int>();
        private int noiresAuDepart;
        // Ce qu'on comptait encore juste avant de perdre les étoiles
        private int niveauAvant;
        private int videsDAffilee;
        private bool perdu;
        private bool sortDePause;

        /// <summary>Vrai si les étoiles baissaient déjà avant de disparaître :
        /// plutôt de la buée qu'un nuage.</summary>
        public bool BaisseProgressive { get; private set; }

        public bool Perdu => perdu;

        private int Repere => Calculs.ReferenceHaute(bonnes);

        private bool RepereFiable => bonnes.Count >= PhotosDeRepere && Repere >= EtoilesDeRepere;

        /// <summary>Vrai si la série n'a encore montré AUCUNE étoile, sur assez
        /// de photos pour en être sûr : capuchon oublié, mise au point perdue,
        /// ciel couvert. (Sans repère, <see cref="Noter"/> ne peut rien dire :
        /// la nuit entière serait passée à photographier du noir.)</summary>
        public bool RienDepuisLeDebut => noiresAuDepart >= PhotosNoiresAuDepart;

        /// <summary>À appeler pour chaque photo, avant Noter. Renvoie vrai UNE
        /// fois, quand on peut affirmer qu'il n'y a rien depuis le début.</summary>
        public bool NoterDepart(int etoiles) {
            if (noiresAuDepart < 0) { return false; } // de vraies étoiles ont été vues
            if (etoiles > EtoilesDeBruit) { noiresAuDepart = -1; return false; }
            noiresAuDepart++;
            return noiresAuDepart == PhotosNoiresAuDepart;
        }

        /// <summary>Note une photo. Renvoie vrai UNE fois, quand le ciel vient
        /// d'être déclaré perdu.</summary>
        public bool Noter(int etoiles) {
            lock (verrou) { return NoterSansVerrou(etoiles); }
        }

        private bool NoterSansVerrou(int etoiles) {
            bool vide = RepereFiable && etoiles < Repere * PartPerdue;
            if (!vide) {
                if (etoiles > 0) { bonnes.Add(etoiles); }
                videsDAffilee = 0;
                perdu = false;
                sortDePause = false;
                return false;
            }
            videsDAffilee++;
            // Juste après une pause, une seule photo vide suffit : on sait
            // déjà que le ciel est couvert
            if (perdu || videsDAffilee < (sortDePause ? 1 : PhotosAvantAlerte)) { return false; }
            perdu = true;
            var dernieres = bonnes.Skip(Math.Max(0, bonnes.Count - 5)).OrderBy(n => n).ToList();
            niveauAvant = dernieres[dernieres.Count / 2];
            BaisseProgressive = niveauAvant < Repere * 0.7;
            return true;
        }

        /// <summary>Cette photo d'essai montre-t-elle un ciel redevenu bon ?
        /// On compare à ce qu'on avait juste AVANT le nuage : une cible qui
        /// descend n'aura plus jamais les étoiles du début de la nuit.</summary>
        public bool CielRevenu(int etoiles) {
            lock (verrou) {
                return RepereFiable && etoiles >= Repere * PartPerdue
                    && etoiles >= PartRevenue * (niveauAvant > 0 ? Math.Min(niveauAvant, Repere) : Repere);
            }
        }

        /// <summary>La pause est finie : on se remet à compter.</summary>
        public void Repartir(bool cielRevenu) {
            lock (verrou) {
                videsDAffilee = 0;
                perdu = false;
                sortDePause = !cielRevenu;
            }
        }
    }

    /// <summary>Comment une attente du ciel s'est terminée.</summary>
    public enum FinDAttente { CielRevenu, TropLong, Interrompue }

    /// <summary>L'attente elle-même : patienter, faire une photo d'essai,
    /// recommencer, sans dépasser la limite.</summary>
    public static class AttenteDuCiel {

        /// <param name="photoDEssai">Nombre d'étoiles d'une photo d'essai, ou
        /// null si elle a échoué.</param>
        /// <param name="doitSortir">Vrai si autre chose prime : retournement
        /// au méridien tout proche, série à conclure…</param>
        public static async Task<FinDAttente> Attendre(
            VeilleEtoiles veille, TimeSpan entreDeuxEssais, Func<TimeSpan> resteAvantLimite,
            Func<CancellationToken, Task<int?>> photoDEssai, Func<bool> doitSortir,
            CancellationToken jeton, Func<TimeSpan, CancellationToken, Task> attendre = null) {

            attendre ??= Task.Delay;
            var pas = TimeSpan.FromSeconds(2);
            while (true) {
                for (var ecoule = TimeSpan.Zero; ecoule < entreDeuxEssais; ecoule += pas) {
                    jeton.ThrowIfCancellationRequested();
                    if (doitSortir()) { return FinDAttente.Interrompue; }
                    if (resteAvantLimite() <= TimeSpan.Zero) { return FinDAttente.TropLong; }
                    await attendre(pas, jeton);
                }
                var etoiles = await photoDEssai(jeton);
                if (etoiles.HasValue && veille.CielRevenu(etoiles.Value)) { return FinDAttente.CielRevenu; }
            }
        }
    }

    /// <summary>
    /// Le déclencheur glissé dans la séquence : juste avant la prochaine photo,
    /// si le ciel est perdu, il retient la série le temps de l'attente.
    /// </summary>
    public class PauseCielTrigger : SequenceTrigger {
        private readonly Func<bool> pauseDemandee;
        private readonly Func<IProgress<ApplicationStatus>, CancellationToken, Task> attente;

        public PauseCielTrigger(Func<bool> pauseDemandee, Func<IProgress<ApplicationStatus>, CancellationToken, Task> attente) {
            this.pauseDemandee = pauseDemandee;
            this.attente = attente;
            Name = Langue.T("Pause si les étoiles disparaissent");
            Description = Langue.T("Mode Débutant : attend que le ciel revienne avant de reprendre les photos");
            Category = "Mode Débutant";
        }

        public override bool ShouldTrigger(ISequenceItem previousItem, ISequenceItem nextItem) {
            return nextItem is TakeExposure && pauseDemandee();
        }

        public override Task Execute(ISequenceContainer context, IProgress<ApplicationStatus> progress, CancellationToken token) {
            return attente(progress, token);
        }

        public override object Clone() => new PauseCielTrigger(pauseDemandee, attente) { Icon = Icon };

        public override string ToString() => "Trigger: " + nameof(PauseCielTrigger);
    }
}
