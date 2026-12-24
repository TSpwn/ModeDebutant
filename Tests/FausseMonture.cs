using ModeDebutant.AlignementPolaire;
using System;
using System.Collections.Generic;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Une monture de théâtre : elle note tous les ordres reçus, et on peut
    /// lui demander de mal se conduire (refuser un arrêt, continuer de
    /// tourner…) pour vérifier que le test de charge réagit bien.
    ///
    /// Le temps y est faux lui aussi : c'est `Avancer`, appelé par l'attente
    /// instantanée des tests, qui fait « tourner » les axes.
    /// </summary>
    public class FausseMonture : IMontureTest {

        public bool Connectee { get; set; } = true;
        /// <summary>Le suivi. On compte aussi combien de fois le test y a touché.</summary>
        public bool SuiviActif {
            get => suiviActif;
            set { suiviActif = value; NbReglagesSuivi++; }
        }
        private bool suiviActif = true;
        public int NbReglagesSuivi { get; private set; }

        /// <summary>Tous les ordres reçus, dans l'ordre : (axe, vitesse).</summary>
        public readonly List<(int axe, double vitesse)> Ordres = new List<(int, double)>();

        /// <summary>Axes dont l'ordre d'ARRÊT lève une exception.</summary>
        public readonly HashSet<int> ArretRefuse = new HashSet<int>();

        /// <summary>Axes qui acceptent l'ordre d'arrêt… mais continuent de tourner.</summary>
        public readonly HashSet<int> ArretIgnore = new HashSet<int>();

        private readonly double[] position = { 150.0, 60.0 };   // degrés
        private readonly double[] vitesse = { 0.0, 0.0 };       // degrés par seconde

        public (double ad, double dec) Position() => (position[0], position[1]);

        /// <summary>Nombre d'ordres de MOUVEMENT à refuser, à partir du troisième (le test est déjà lancé).</summary>
        public int PousseesRefusees;

        public void Bouger(int axe, double v) {
            Ordres.Add((axe, v));
            if (v != 0 && PousseesRefusees > 0 && NbMouvements > 2) {
                PousseesRefusees--;
                throw new InvalidOperationException("ordre perdu");
            }
            if (v == 0 && ArretRefuse.Contains(axe)) {
                throw new InvalidOperationException("la monture ne répond pas");
            }
            if (v == 0 && ArretIgnore.Contains(axe)) { return; }   // ordre « accepté », axe toujours en marche
            vitesse[axe] = v;
        }

        /// <summary>La fausse horloge : elle n'avance que quand le test « attend ».</summary>
        public DateTime Heure { get; private set; } = new DateTime(2026, 12, 9, 22, 0, 0, DateTimeKind.Utc);

        /// <summary>Fait passer le temps : l'horloge tourne, les axes en marche avancent.</summary>
        public void Avancer(int millisecondes) {
            Heure = Heure.AddMilliseconds(millisecondes);
            for (int axe = 0; axe < 2; axe++) {
                position[axe] += vitesse[axe] * millisecondes / 1000.0;
            }
        }

        public int NbMouvements => Ordres.FindAll(o => o.vitesse != 0).Count;
        public int NbArrets(int axe) => Ordres.FindAll(o => o.axe == axe && o.vitesse == 0).Count;
    }
}
