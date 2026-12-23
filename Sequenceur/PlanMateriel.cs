using System;
using System.Collections.Generic;

namespace ModeDebutant.Sequenceur {

    // ------------------------------------------------------------------
    // LES DÉCISIONS, sans aucun matériel : quoi ajouter à la nuit, dans
    // quel ordre, et que faire quand ça rate. Rien ici ne parle à
    // N.I.N.A. — c'est ce qui permet de tout vérifier par des tests
    // automatiques (Tests\PlanMaterielTests.cs), sans télescope.
    // ------------------------------------------------------------------

    /// <summary>Ce qui est branché côté guidage.</summary>
    public enum TypeGuideur {
        /// <summary>Rien n'est connecté.</summary>
        Aucun,
        /// <summary>« Direct Guider » : N.I.N.A. bouge un peu la monture entre
        /// deux photos (dithering), mais PERSONNE ne regarde d'étoile. Il n'y
        /// a donc pas de guidage à démarrer.</summary>
        DitherSeul,
        /// <summary>Une vraie caméra de guidage (PHD2…).</summary>
        Vrai
    }

    /// <summary>Ce qu'on fait UNE fois, entre le centrage et la première photo.</summary>
    public enum EtapeMateriel { PoserFiltre, MiseAuPoint, DemarrerGuidage }

    /// <summary>Ce que N.I.N.A. surveille PENDANT la série.</summary>
    public enum VeilleMateriel { MiseAuPointTemps, MiseAuPointTemperature, MiseAuPointNettete, MiseAuPointFiltre, ReprendreGuidage }

    /// <summary>Le matériel et les réglages, tels qu'ils sont au moment du GO.</summary>
    public sealed class SituationMateriel {
        public bool FocuserConnecte { get; set; }
        public bool MiseAuPointVoulue { get; set; }
        public bool RoueConnectee { get; set; }
        public bool FiltreChoisi { get; set; }
        public TypeGuideur Guideur { get; set; }
    }

    /// <summary>
    /// Ce que le matériel ajoute à la série. Sans moteur de mise au point ni
    /// caméra de guidage, le plan est VIDE : la séquence est exactement la
    /// même qu'avant.
    /// </summary>
    public sealed class PlanMateriel {

        public IReadOnlyList<EtapeMateriel> AvantLesPhotos { get; }
        public IReadOnlyList<VeilleMateriel> PendantLesPhotos { get; }

        /// <summary>Arrêter le guidage en premier, à la fin (avant de parquer).</summary>
        public bool ArreterGuidageALaFin { get; }

        public bool EstVide => AvantLesPhotos.Count == 0 && PendantLesPhotos.Count == 0 && !ArreterGuidageALaFin;
        public bool AvecMiseAuPoint { get; }
        public bool AvecGuidage => ArreterGuidageALaFin;

        private PlanMateriel(SituationMateriel s) {
            var avant = new List<EtapeMateriel>();
            var pendant = new List<VeilleMateriel>();

            if (s.FocuserConnecte && s.MiseAuPointVoulue) {
                AvecMiseAuPoint = true;
                // Le filtre d'abord : chaque filtre déplace un peu le point de
                // netteté. Régler à travers le mauvais ne servirait à rien.
                if (s.RoueConnectee && s.FiltreChoisi) { avant.Add(EtapeMateriel.PoserFiltre); }
                avant.Add(EtapeMateriel.MiseAuPoint);
                pendant.Add(VeilleMateriel.MiseAuPointTemps);
                pendant.Add(VeilleMateriel.MiseAuPointTemperature);
                pendant.Add(VeilleMateriel.MiseAuPointNettete);
                if (s.RoueConnectee) { pendant.Add(VeilleMateriel.MiseAuPointFiltre); }
            }

            if (s.Guideur == TypeGuideur.Vrai) {
                // En dernier : la mise au point et le centrage bougent le
                // télescope ou floutent l'étoile guide.
                avant.Add(EtapeMateriel.DemarrerGuidage);
                pendant.Add(VeilleMateriel.ReprendreGuidage);
                ArreterGuidageALaFin = true;
            }

            AvantLesPhotos = avant;
            PendantLesPhotos = pendant;
        }

        public static PlanMateriel Etablir(SituationMateriel situation) {
            return new PlanMateriel(situation ?? new SituationMateriel());
        }

        /// <summary>
        /// Quel guideur est branché ? L'identifiant « Direct_Guider » est celui
        /// que N.I.N.A. 3.2 donne à son guideur sans caméra.
        /// </summary>
        public static TypeGuideur ReconnaitreGuideur(bool connecte, string identifiant) {
            if (!connecte) { return TypeGuideur.Aucun; }
            return string.Equals(identifiant, "Direct_Guider", StringComparison.OrdinalIgnoreCase)
                ? TypeGuideur.DitherSeul : TypeGuideur.Vrai;
        }
    }

    /// <summary>Ce que le garde-fou décide après un échec.</summary>
    public enum DecisionGarde { Continuer, Pause, Abandon }

    /// <summary>
    /// Évite de s'acharner. Sans lui, une mise au point qui échoue (nuages)
    /// serait retentée par N.I.N.A. avant CHAQUE photo : dix minutes perdues à
    /// chaque fois, et plus de série. Ici : un échec = on laisse reposer, puis
    /// on réessaie ; trop d'échecs de suite = on n'essaie plus de la nuit.
    /// </summary>
    public sealed class GardeFou {

        private readonly int echecsAvantPause;
        private readonly TimeSpan dureePause;
        private readonly int echecsAvantAbandon;
        private DateTime repriseLe;

        /// <param name="echecsAvantAbandon">0 = ne jamais abandonner.</param>
        public GardeFou(int echecsAvantPause, TimeSpan dureePause, int echecsAvantAbandon) {
            this.echecsAvantPause = Math.Max(1, echecsAvantPause);
            this.dureePause = dureePause;
            this.echecsAvantAbandon = echecsAvantAbandon;
        }

        public int EchecsDeSuite { get; private set; }
        public bool EnPause { get; private set; }
        public bool Abandonne { get; private set; }

        public DecisionGarde Echec(DateTime maintenant) {
            EchecsDeSuite++;
            if (Abandonne || (echecsAvantAbandon > 0 && EchecsDeSuite >= echecsAvantAbandon)) {
                Abandonne = true;
                EnPause = false;
                return DecisionGarde.Abandon;
            }
            if (EchecsDeSuite < echecsAvantPause) { return DecisionGarde.Continuer; }
            // (Après une pause, le compte n'est pas remis à zéro : un nouvel
            // échec relance aussitôt une pause, sans refaire plusieurs essais.)
            EnPause = true;
            repriseLe = maintenant + dureePause;
            return DecisionGarde.Pause;
        }

        public void Reussite() {
            EchecsDeSuite = 0;
            EnPause = false;
        }

        /// <summary>
        /// La cause est connue et passée (les étoiles sont revenues) : on
        /// repart de zéro, sans attendre la fin de la pause. Un abandon, lui,
        /// reste un abandon.
        /// </summary>
        public void Pardonner() {
            if (Abandonne) { return; }
            EchecsDeSuite = 0;
            EnPause = false;
        }

        /// <summary>La pause est-elle finie ? Répond « oui » UNE seule fois.</summary>
        public bool PauseFinie(DateTime maintenant) {
            if (!EnPause || maintenant < repriseLe) { return false; }
            EnPause = false;
            return true;
        }
    }

    /// <summary>Ce qui vient après les photos.</summary>
    public enum Escale { Flats, Darks, Fin }

    /// <summary>Pourquoi N.I.N.A. n'a pas trouvé de bon temps de pose.</summary>
    public enum SouciFlat { TropSombre, TropClair, LumiereInstable }

    /// <summary>Les décisions sur les flats.</summary>
    public static class PlanFlats {

        // La fourchette où N.I.N.A. cherche le temps de pose. En dessous de
        // 10 ms, l'obturateur et le scintillement de l'écran laissent des
        // bandes ; au-delà de 10 s, l'étape n'en finirait plus.
        public const double PoseMin = 0.01;
        public const double PoseMax = 10.0;

        // Clarté visée : 40 % (à 10 % près) de ce que le capteur peut compter.
        // Avec une caméra couleur, les pixels verts reçoivent à peu près le
        // double de la moyenne : à 40 % ils restent sous le plafond, là où
        // les 50 % proposés par N.I.N.A. les frôleraient.
        public const double Cible = 0.40;
        public const double Tolerance = 0.10;

        /// <summary>
        /// L'ordre : photos → flats → darks. Les flats exigent que RIEN n'ait
        /// bougé (netteté, orientation de la caméra) et demandent votre
        /// présence deux ou trois minutes ; ensuite le bouchon, et les darks
        /// tournent seuls. Reportés (ciel de l'aube), ils passent après.
        /// </summary>
        public static Escale EscaleSuivante(bool flatsVoulus, bool flatsRegles, bool flatsReportes, bool darksVoulus, bool darksRegles) {
            bool flats = flatsVoulus && !flatsRegles;
            bool darks = darksVoulus && !darksRegles;
            if (flats && (!flatsReportes || !darks)) { return Escale.Flats; }
            return darks ? Escale.Darks : Escale.Fin;
        }

        /// <summary>
        /// Lit l'échec dans le dernier temps de pose essayé : collé au maximum,
        /// il manquait de lumière ; collé au minimum, il y en avait trop ;
        /// entre les deux, la lumière changeait d'une image à l'autre.
        /// </summary>
        public static SouciFlat Diagnostiquer(double dernierePose) {
            if (dernierePose >= PoseMax * 0.9) { return SouciFlat.TropSombre; }
            if (dernierePose <= PoseMin * 2) { return SouciFlat.TropClair; }
            return SouciFlat.LumiereInstable;
        }

        /// <summary>
        /// Trop de pixels « pleins » ? Quelques-uns (pixels chauds) sont
        /// normaux ; plus de 1 % de l'image, le flat est brûlé par endroits.
        /// </summary>
        public static bool EstSature(double maximum, long pixelsAuMaximum, int bits, long pixelsTotal) {
            if (bits <= 0 || pixelsTotal <= 0) { return false; }
            double plafond = Math.Pow(2, bits) - 1;
            return maximum >= plafond * 0.98 && pixelsAuMaximum > pixelsTotal * 0.01;
        }

        /// <summary>Luminosité d'un vrai panneau à flats : le milieu de sa plage.</summary>
        public static int LuminositePanneau(int mini, int maxi) {
            return maxi <= mini ? Math.Max(0, maxi) : mini + (maxi - mini) / 2;
        }
    }
}
