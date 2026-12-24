using NINA.Core.Enum;
using NINA.Equipment.Interfaces.Mediator;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace ModeDebutant.AlignementPolaire {

    /// <summary>
    /// Test de charge de la monture.
    ///
    /// Objectif : savoir si la monture obéit vraiment quand les moteurs
    /// travaillent — et surtout si elle S'ARRÊTE quand on le lui demande.
    /// Un ordre d'arrêt perdu laisse l'axe en roue libre : la monture part
    /// n'importe où et rien ne le signale. C'est ce qui ruine une nuit.
    ///
    /// ── Pourquoi la mesure est délicate ──────────────────────────────
    /// On ne lit pas la monture en direct : N.I.N.A. tient une copie de sa
    /// position, rafraîchie à intervalle régulier (réglage « Device polling
    /// interval », 2 s par défaut). Relire trop tôt après l'ordre d'arrêt
    /// renvoie donc une valeur d'AVANT l'arrêt, et on conclut à tort que
    /// l'axe continue de bouger.
    ///
    /// D'où deux précautions :
    ///   1. on attend largement plus que l'intervalle de rafraîchissement
    ///      avant de commencer à mesurer ;
    ///   2. on ne compare pas à un seuil fixe mais à la dérive mesurée au
    ///      repos en début de test — ce qui absorbe d'un coup le suivi
    ///      sidéral, les arrondis et la latence de rafraîchissement.
    /// </summary>
    /// <summary>
    /// Ce que le test demande à une monture — et rien d'autre. Passer par ce
    /// petit « contrat » plutôt que par N.I.N.A. directement permet de
    /// brancher une FAUSSE monture dans les tests automatiques (une qui
    /// refuse de s'arrêter, par exemple) sans sortir le matériel.
    /// </summary>
    public interface IMontureTest {
        bool Connectee { get; }
        bool SuiviActif { get; set; }
        /// <summary>Position en degrés (ascension droite, déclinaison).</summary>
        (double ad, double dec) Position();
        /// <summary>Fait tourner un axe (0 ou 1) ; vitesse 0 = arrêt. Lève une exception si la monture refuse.</summary>
        void Bouger(int axe, double vitesse);
    }

    /// <summary>La vraie monture, vue à travers N.I.N.A.</summary>
    public class MontureNina : IMontureTest {
        private readonly ITelescopeMediator mediateur;
        public MontureNina(ITelescopeMediator mediateur) { this.mediateur = mediateur; }
        public bool Connectee => mediateur.GetInfo().Connected;
        public bool SuiviActif {
            get => mediateur.GetInfo().TrackingEnabled;
            set => mediateur.SetTrackingEnabled(value);
        }
        public (double ad, double dec) Position() {
            // Lue à l'instant sur la monture. GetInfo() donne une copie qui a
            // jusqu'à deux secondes de retard : après une poussée de deux
            // secondes, on y lisait encore la position de départ.
            var directe = mediateur.GetCurrentPosition();
            if (directe != null) { return (directe.RADegrees, directe.Dec); }
            var info = mediateur.GetInfo();
            return (info.RightAscension * 15.0, info.Declination);
        }
        public void Bouger(int axe, double vitesse) {
            // MoveAxis ne renvoie rien : seule une exception signale un refus.
            mediateur.MoveAxis(axe == 0 ? TelescopeAxes.Primary : TelescopeAxes.Secondary, vitesse);
        }
    }

    public class TestCharge {

        private readonly IMontureTest monture;

        /// <summary>
        /// Comment prendre une photo. Fournie par l'écran appelant : le test
        /// n'a pas à connaître la caméra, il a juste besoin de savoir
        /// occuper l'USB et l'alimentation pendant qu'il fait travailler les
        /// moteurs. null = pas de caméra pendant le test.
        /// </summary>
        private readonly Func<double, CancellationToken, Task> prendreUnePhoto;

        public TestCharge(ITelescopeMediator telescopeMediator,
                          Func<double, CancellationToken, Task> prendreUnePhoto = null)
            : this(new MontureNina(telescopeMediator), prendreUnePhoto) { }

        public TestCharge(IMontureTest monture,
                          Func<double, CancellationToken, Task> prendreUnePhoto = null) {
            this.monture = monture;
            this.prendreUnePhoto = prendreUnePhoto;
        }

        // ------------------------------------------------------------------
        // Réglages du test
        // ------------------------------------------------------------------

        public class Options {
            /// <summary>Vitesse de déplacement, en degrés par seconde.</summary>
            public double Vitesse = 1.5;

            /// <summary>Durée de chaque poussée, en millisecondes.</summary>
            public int DureeMouvementMs = 2000;

            /// <summary>Nombre d'allers-retours.</summary>
            public int NbCycles = 4;

            /// <summary>
            /// Faire tourner la caméra en boucle pendant le test. C'est ce qui
            /// reproduit les conditions réelles d'une séance : la monture et la
            /// caméra se partagent l'USB et l'alimentation, exactement comme
            /// pendant un alignement polaire.
            /// </summary>
            public bool AvecCamera = false;

            /// <summary>Durée des poses de la caméra, en secondes.</summary>
            public double PoseCamera = 2.0;

            /// <summary>
            /// Comment patienter (millisecondes). Les tests automatiques la
            /// remplacent par une attente instantanée : ils déroulent ainsi
            /// en un clin d'œil un test qui dure plusieurs minutes.
            /// </summary>
            public Func<int, CancellationToken, Task> Attendre = (ms, jeton) => Task.Delay(ms, jeton);

            /// <summary>L'heure qu'il est. Les tests automatiques fournissent une fausse horloge, qui avance avec leur fausse attente.</summary>
            public Func<DateTime> Maintenant = () => DateTime.UtcNow;

            public string Nom => NbCycles == 0 ? Langue.T("verification du suivi")
                : AvecCamera ? Langue.T("DUR (moteurs + caméra)") : "normal";

            /// <summary>Vrai quand on ne fait que mesurer la dérive au repos.</summary>
            public bool SuiviSeulement => NbCycles == 0;
        }

        public static Options Normal() => new Options();

        /// <summary>
        /// Vérification du suivi seule : on ne bouge rien, on regarde juste si
        /// la position reste stable. Une monture qui suit garde des
        /// coordonnées constantes ; une monture à l'arrêt voit sa position
        /// rapportée dériver à la vitesse sidérale (15″/s). 20 secondes
        /// suffisent pour faire la différence sans aucune ambiguïté.
        /// </summary>
        public static Options VerificationSuivi() => new Options { NbCycles = 0, AvecCamera = false };

        /// <summary>
        /// Mode dur : plus vite, plus longtemps, avec la caméra qui travaille
        /// en même temps. C'est le test qui ressemble à un vrai TPPA.
        /// </summary>
        public static Options Dur() => new Options {
            Vitesse = 3.0,
            DureeMouvementMs = 5000,
            NbCycles = 6,
            AvecCamera = true,
            PoseCamera = 2.0
        };

        // ------------------------------------------------------------------
        // Résultat
        // ------------------------------------------------------------------

        public class Resultat {
            public int Mesures;                 // nombre d'allers ou retours evalues
            public int PasBouge;                // commande, mais au moins un axe n'a pas bouge
            /// <summary>Les axes (0 et 1) restés immobiles au moins une fois alors qu'ils devaient tourner.</summary>
            public readonly SortedSet<int> AxesImmobiles = new SortedSet<int>();
            public int PasArrete;               // continue apres l'ordre d'arret
            public int ArretsRefuses;           // ordres d'arret refuses par la monture (exception)
            /// <summary>Pourquoi le test s'est arrêté avant la fin, en clair (vide = il est allé au bout).</summary>
            public string Abandon = "";
            public int Deconnexions;
            public int Erreurs;
            public int PhotosPrises;
            public bool Interrompu;
            /// <summary>Le suivi marchait avant le test, et on ne l'a pas remis (monture dont on n'est plus sûr).</summary>
            public bool SuiviNonRemis;
            public double DeriveReposDegParSec;
            /// <summary>Faux si la mesure du suivi a été coupée ou si la liaison
            /// a décroché : la dérive vaut alors 0 sans avoir été mesurée, et
            /// « 0 » se lirait « le suivi fonctionne ».</summary>
            public bool DeriveFiable => !Interrompu && Abandon == "" && Deconnexions == 0 && Erreurs == 0;
            public readonly List<string> Journal = new List<string>();

            public void Noter(string ligne) {
                Journal.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + ligne);
            }
        }

        // ------------------------------------------------------------------
        // Constantes de mesure
        // ------------------------------------------------------------------

        /// <summary>Durée de la mesure de dérive au repos, en secondes.</summary>
        private const int DureeReposSec = 20;

        /// <summary>
        /// Attente après l'ordre d'arrêt avant de commencer à mesurer.
        /// Doit dépasser confortablement l'intervalle de rafraîchissement de
        /// N.I.N.A. (2 s par défaut) plus le temps de freinage de la monture.
        /// </summary>
        private const int AttenteApresStopMs = 5000;

        /// <summary>Premier coup d'œil après l'ordre d'arrêt : le temps de freiner, puis deux mesures rapprochées.</summary>
        private const int FreinageMs = 1000, ControleRapideMs = 750;

        /// <summary>Durée de la fenêtre d'observation après l'arrêt, en secondes.</summary>
        private const int FenetreControleSec = 6;

        /// <summary>
        /// Marge au-dessus de la dérive au repos, en degrés par seconde.
        /// 0,01°/s = 36″/s, soit plus du double du rythme sidéral : on ne
        /// déclenche que sur un mouvement franc, jamais sur du bruit.
        /// </summary>
        private const double MargeDegParSec = 0.010;

        /// <summary>Fraction du déplacement attendu à partir de laquelle on dit « ça a bougé ».</summary>
        private const double FractionMouvementAttendu = 0.10;

        // ------------------------------------------------------------------

        private (double ad, double dec) Position() => monture.Position();

        /// <summary>Le déplacement de chaque axe, en degrés.</summary>
        private static double[] EcartParAxe((double ad, double dec) a, (double ad, double dec) b) {
            // L'ascension droite boucle a 360 deg : on prend le plus court chemin
            double dad = Math.Abs(a.ad - b.ad);
            if (dad > 180) { dad = 360 - dad; }
            return new[] { dad, Math.Abs(a.dec - b.dec) };
        }

        private static double Ecart((double ad, double dec) a, (double ad, double dec) b) {
            var axes = EcartParAxe(a, b);
            return axes[0] + axes[1];
        }

        /// <summary>
        /// Quels axes n'ont pas suivi la poussée ? Chacun est jugé seul : si on
        /// additionnait, un axe qui tourne cacherait l'autre, resté immobile.
        /// </summary>
        private static List<int> AxesRestesImmobiles(double[] parcouru, double attendu) {
            var immobiles = new List<int>();
            for (int axe = 0; axe <= 1; axe++) {
                if (parcouru[axe] < attendu * FractionMouvementAttendu) { immobiles.Add(axe); }
            }
            // En passant par-dessus le pôle, la déclinaison redescend de l'autre
            // côté (elle peut sembler inchangée) et l'ascension droite saute de
            // 180° : ce saut prouve que l'axe 2 a tourné.
            if (parcouru[0] > 90) { immobiles.Remove(1); }
            return immobiles;
        }

        private bool Connectee() {
            try { return monture.Connectee; } catch { return false; }
        }

        /// <summary>Donne un ordre à un axe. Renvoie null si tout va bien, sinon le message d'erreur.</summary>
        private string Bouger(int axe, double vitesse) {
            try {
                monture.Bouger(axe, vitesse);
                return null;
            } catch (Exception ex) {
                return string.IsNullOrEmpty(ex.Message) ? ex.GetType().Name : ex.Message;
            }
        }

        public static string NomAxe(int axe) => axe == 0 ? Langue.T("axe 1 (ascension droite)") : Langue.T("axe 2 (déclinaison)");

        /// <summary>
        /// L'ordre d'arrêt, donné aux DEUX axes quoi qu'il arrive : un refus
        /// sur le premier ne doit surtout pas empêcher d'arrêter le second.
        /// (Avant la 0.9.2, « !Bouger(0, 0) || !Bouger(1, 0) » sautait le
        /// second arrêt quand le premier échouait : le « || » de C# n'évalue
        /// pas sa partie droite si la gauche suffit à conclure.)
        /// Renvoie la liste des refus, en clair ; vide = les deux ordres sont passés.
        /// </summary>
        private List<string> ArreterLesAxes(Resultat r) {
            var refus = new List<string>();
            for (int axe = 0; axe <= 1; axe++) {
                string erreur = Bouger(axe, 0);
                if (erreur == null) { continue; }
                r.ArretsRefuses++;
                r.Erreurs++;
                refus.Add(NomAxe(axe) + " : " + erreur);
                r.Noter(Langue.T("ORDRE D'ARRET REFUSE — ") + NomAxe(axe) + " : " + erreur);
            }
            return refus;
        }

        /// <summary>
        /// Observe la position pendant N secondes et renvoie la vitesse de
        /// déplacement observée, en degrés par seconde.
        /// </summary>
        private async Task<double> MesurerDerive(int secondes, Options o, Resultat r, CancellationToken jeton) {
            var debut = Position();
            var t0 = o.Maintenant();
            for (int i = 0; i < secondes; i++) {
                await o.Attendre(1000, jeton);
                if (!Connectee()) { r.Deconnexions++; }
            }
            // Le temps VRAIMENT écoulé (une attente « d'une seconde » dure
            // toujours un peu plus, surtout quand l'ordinateur est occupé)
            double duree = (o.Maintenant() - t0).TotalSeconds;
            return duree > 0 ? Ecart(debut, Position()) / duree : 0;
        }

        /// <summary>
        /// Juste après l'ordre d'arrêt : un axe tourne-t-il encore presque aussi
        /// vite ? N.I.N.A. garde pour elle les refus de la monture (elle écrit
        /// l'erreur dans son journal et rend la main) : seule la position le
        /// dit. Et on ne peut pas attendre la mesure complète, dix secondes plus
        /// loin : à 3° par seconde, le tube aurait le temps de toucher le trépied.
        /// Deux mesures de suite, pour ne pas confondre avec un simple freinage.
        /// Renvoie la vitesse constatée (0 = l'arrêt est en bonne voie).
        /// </summary>
        private async Task<double> VitesseSiEncoreLancee(double[] vitessePoussee, Options o, CancellationToken jeton) {
            await o.Attendre(FreinageMs, jeton);
            double constatee = 0;
            var avant = Position();
            var t = o.Maintenant();
            for (int i = 0; i < 2; i++) {
                await o.Attendre(ControleRapideMs, jeton);
                var apres = Position();
                var maintenant = o.Maintenant();
                double duree = (maintenant - t).TotalSeconds;
                if (duree <= 0) { return 0; }
                var ecart = EcartParAxe(avant, apres);
                bool lancee = false;
                for (int axe = 0; axe <= 1; axe++) {
                    double v = ecart[axe] / duree;
                    if (vitessePoussee[axe] >= o.Vitesse * FractionMouvementAttendu && v >= vitessePoussee[axe] * 0.5) {
                        lancee = true;
                        constatee = Math.Max(constatee, v);
                    }
                }
                if (!lancee) { return 0; }
                avant = apres;
                t = maintenant;
            }
            return constatee;
        }

        // ------------------------------------------------------------------

        public async Task<Resultat> Lancer(Options o, Action<string> dire, CancellationToken jeton) {
            var r = new Resultat();
            r.Noter(Langue.T("Test ") + o.Nom + Langue.T(" — vitesse ") + o.Vitesse.ToString("0.0", CultureInfo.InvariantCulture)
                + Langue.T(" deg/s, poussees de ") + (o.DureeMouvementMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)
                + " s, " + o.NbCycles + Langue.T(" cycles"));

            if (!Connectee()) {
                r.Noter(Langue.T("ARRET : monture non connectee"));
                r.Interrompu = true;
                return r;
            }

            // On memorise l'etat du suivi pour le rendre tel qu'on l'a trouve.
            // Voir la note sur MoveAxis(0) dans le bloc finally.
            bool suiviAuDepart = false;
            try { suiviAuDepart = monture.SuiviActif; } catch (Exception ex) { ErreurIgnoree.Noter("lire l'état du suivi avant le test de la monture", ex); }

            // A-t-on demandé au moins un mouvement ? Sinon il n'y aura rien à arrêter.
            bool mouvementCommande = false;
            // Le dernier mouvement a-t-il été suivi d'un arrêt MESURÉ ? (false =
            // test interrompu entre l'ordre de bouger et le contrôle de l'arrêt)
            bool arretMesure = true;
            // Au-delà de cette vitesse, la monture bouge encore
            double seuil = MargeDegParSec;

            // La caméra tourne en tâche de fond pendant tout le test
            CancellationTokenSource arretCamera = null;
            Task boucleCamera = null;

            try {
                if (o.AvecCamera && prendreUnePhoto != null) {
                    arretCamera = CancellationTokenSource.CreateLinkedTokenSource(jeton);
                    boucleCamera = BoucleCamera(o.PoseCamera, r, arretCamera.Token);
                    r.Noter(Langue.T("Camera lancee en boucle (poses de ")
                        + o.PoseCamera.ToString("0.0", CultureInfo.InvariantCulture) + " s)");
                } else if (o.AvecCamera) {
                    r.Noter(Langue.T("Camera indisponible : test des moteurs seuls"));
                }

                // ---- Phase 1 : dérive au repos (la référence) ---------------
                dire(Langue.T("Phase 1/3 — mesure au repos (") + DureeReposSec + Langue.T(" s), ne touchez à rien…"));
                r.DeriveReposDegParSec = await MesurerDerive(DureeReposSec, o, r, jeton);
                r.Noter(Langue.T("Derive au repos : ") + (r.DeriveReposDegParSec * 3600).ToString("0.0", CultureInfo.InvariantCulture)
                    + Langue.T(" arcsec/s"));

                seuil = r.DeriveReposDegParSec + MargeDegParSec;
                double attendu = o.Vitesse * (o.DureeMouvementMs / 1000.0);

                // ---- Phase 2 : sous charge ----------------------------------
                // Dès qu'un arrêt est refusé, ou que la monture bouge encore après
                // un arrêt, on ne commande PLUS AUCUN mouvement : le test s'arrête là.
                for (int cycle = 1; cycle <= o.NbCycles && !jeton.IsCancellationRequested && r.Abandon == ""; cycle++) {
                    foreach (var sens in new[] { 1.0, -1.0 }) {
                        if (jeton.IsCancellationRequested || r.Abandon != "") { break; }

                        string etiquette = Langue.T("cycle ") + cycle + "/" + o.NbCycles + (sens > 0 ? Langue.T(" aller") : Langue.T(" retour"));
                        dire(Langue.T("Phase 2/3 — ") + etiquette + "…");

                        var depart = Position();

                        // Les deux axes ensemble : pire cas pour l'alimentation.
                        // (Si le premier refuse de partir, on ne lance pas le second.)
                        mouvementCommande = true;
                        arretMesure = false;
                        string refusDepart = Bouger(0, o.Vitesse * sens) ?? Bouger(1, o.Vitesse * sens);
                        if (refusDepart != null) {
                            r.Erreurs++;
                            r.Noter(etiquette + Langue.T(" | ordre de mouvement refuse : ") + refusDepart);
                        }
                        var debutPoussee = o.Maintenant();
                        await o.Attendre(o.DureeMouvementMs, jeton);

                        var parcouruParAxe = EcartParAxe(depart, Position());
                        double dureePoussee = Math.Max(0.001, (o.Maintenant() - debutPoussee).TotalSeconds);
                        var immobiles = AxesRestesImmobiles(parcouruParAxe, attendu);
                        bool aBouge = immobiles.Count == 0;

                        // L'ORDRE D'ARRÊT — le moment de vérité
                        var refus = ArreterLesAxes(r);
                        if (refus.Count > 0) {
                            r.Abandon = Langue.T("Ordre d'arrêt refusé pendant le ") + etiquette + " — " + string.Join(" ; ", refus);
                            r.Noter(Langue.T("TEST INTERROMPU : ") + r.Abandon);
                            break;
                        }

                        dire(Langue.T("Phase 2/3 — ") + etiquette + Langue.T(" : contrôle de l'arrêt…"));
                        double deriveApres = await VitesseSiEncoreLancee(
                            new[] { parcouruParAxe[0] / dureePoussee, parcouruParAxe[1] / dureePoussee }, o, jeton);
                        if (deriveApres == 0) {
                            // On laisse largement le temps à la monture de freiner
                            // ET à N.I.N.A. de rafraîchir sa copie de la position
                            await o.Attendre(AttenteApresStopMs - FreinageMs - 2 * ControleRapideMs, jeton);
                            deriveApres = await MesurerDerive(FenetreControleSec, o, r, jeton);
                        }
                        bool sestArrete = deriveApres <= seuil;
                        arretMesure = true;

                        if (!aBouge) { r.PasBouge++; r.AxesImmobiles.UnionWith(immobiles); }
                        if (!sestArrete) { r.PasArrete++; }
                        if (!Connectee()) { r.Deconnexions++; }
                        r.Mesures++;

                        r.Noter(etiquette
                            + Langue.T(" | parcouru ") + parcouruParAxe[0].ToString("0.00", CultureInfo.InvariantCulture)
                            + " + " + parcouruParAxe[1].ToString("0.00", CultureInfo.InvariantCulture)
                            + Langue.T(" deg (attendu ~") + attendu.ToString("0.0", CultureInfo.InvariantCulture) + ")"
                            + Langue.T(" | apres arret ") + (deriveApres * 3600).ToString("0.0", CultureInfo.InvariantCulture)
                            + Langue.T(" arcsec/s (seuil ") + (seuil * 3600).ToString("0.0", CultureInfo.InvariantCulture) + ")"
                            + (aBouge ? "" : Langue.T("  >> N'A PAS BOUGE") + " : " + string.Join(", ", immobiles.ConvertAll(NomAxe)))
                            + (sestArrete ? "" : Langue.T("  >> NE S'EST PAS ARRETE")));

                        if (!sestArrete) {
                            r.Abandon = etiquette + Langue.T(" : encore ")
                                + (deriveApres * 3600).ToString("0", CultureInfo.InvariantCulture)
                                + Langue.T("″/s après l'ordre d'arrêt, pour un seuil de ")
                                + (seuil * 3600).ToString("0", CultureInfo.InvariantCulture) + "″/s";
                            r.Noter(Langue.T("TEST INTERROMPU : la monture bouge encore apres l'ordre d'arret — ") + r.Abandon);
                            break;
                        }
                    }
                }

                dire(Langue.T("Phase 3/3 — arrêt des axes…"));
            } catch (OperationCanceledException) {
                r.Interrompu = true;
                r.Noter(Langue.T("Test interrompu"));
            } catch (Exception ex) {
                r.Erreurs++;
                r.Noter(Langue.T("EXCEPTION : ") + ex.Message);
            } finally {
                // ⚠ MoveAxis(axe, 0) n'est PAS anodin sur cette monture : il
                // arrete l'axe pour de bon, SUIVI SIDERAL COMPRIS. Constate le
                // 22 sept 2026 — la « verification du suivi » coupait le suivi
                // qu'elle venait de mesurer, et l'utilisateur se retrouvait a
                // l'arret sans comprendre pourquoi.
                //
                // Deux regles depuis :
                //   1. on n'arrete que les axes qu'on a soi-meme mis en marche
                //      (en mode verification du suivi, ou si le test est
                //      interrompu pendant la mesure au repos, aucun mouvement
                //      n'a ete commande : il n'y a rien a arreter) ;
                //   2. apres un arret, on remet le suivi dans l'etat ou on
                //      l'avait trouve — SAUF si le test a ete abandonne (arret
                //      refuse ou monture qui bouge encore), ou s'il y a eu la
                //      moindre erreur ou coupure de liaison : une monture dont
                //      on n'est plus sur, on ne lui donne plus aucun ordre. On
                //      le dit, et c'est a l'utilisateur de decider (0.9.3 puis
                //      0.9.10, a la demande du mainteneur de N.I.N.A.).
                if (mouvementCommande) {
                    // Dernier arrêt, des deux axes, chacun de son côté — même
                    // (surtout) si le test vient d'être interrompu.
                    var derniersRefus = ArreterLesAxes(r);
                    if (derniersRefus.Count > 0 && r.Abandon == "") {
                        r.Abandon = Langue.T("Ordre d'arrêt refusé à la fin du test — ") + string.Join(" ; ", derniersRefus);
                    }
                    // Interrompu en plein mouvement : l'ordre d'arrêt est parti,
                    // mais personne n'a regardé si la monture l'a suivi. On
                    // mesure AVANT de remettre le suivi ou d'annoncer la fin.
                    // (Jeton neuf : celui du test est déjà annulé.)
                    if (!arretMesure && r.Abandon == "") {
                        await ControlerDernierArret(o, r, seuil, dire);
                    }
                    if (r.Abandon != "") {
                        r.SuiviNonRemis = suiviAuDepart;
                        r.Noter(Langue.T("Suivi laisse tel quel : test abandonne, plus aucun ordre a la monture"));
                    } else if (r.Erreurs > 0 || r.Deconnexions > 0) {
                        r.SuiviNonRemis = suiviAuDepart;
                        r.Noter(Langue.T("Suivi laisse tel quel : erreur ou coupure de liaison pendant le test"));
                    } else {
                        try {
                            monture.SuiviActif = suiviAuDepart;
                            r.Noter(Langue.T("Suivi remis dans son etat initial : ") + suiviAuDepart);
                        } catch (Exception ex) {
                            r.Noter(Langue.T("Impossible de remettre le suivi : ") + ex.Message);
                        }
                    }
                }

                if (arretCamera != null) {
                    arretCamera.Cancel();
                    try { if (boucleCamera != null) { await boucleCamera; } } catch (Exception ex) { ErreurIgnoree.Noter("arrêter les photos du test de la monture", ex); }
                    arretCamera.Dispose();
                }
                r.Noter(Langue.T("Fin — ") + r.Mesures + Langue.T(" mesures, ") + r.PasArrete + Langue.T(" sans arret, ")
                    + r.PasBouge + Langue.T(" sans mouvement, ") + r.Deconnexions + Langue.T(" coupures, ")
                    + r.PhotosPrises + Langue.T(" photos"));
            }

            return r;
        }

        /// <summary>Après une interruption : la monture s'est-elle vraiment arrêtée ?</summary>
        private async Task ControlerDernierArret(Options o, Resultat r, double seuil, Action<string> dire) {
            try {
                dire(Langue.T("Vérification que la monture est arrêtée") + "…");
                await o.Attendre(AttenteApresStopMs, CancellationToken.None);
                double derive = await MesurerDerive(FenetreControleSec, o, r, CancellationToken.None);
                if (!Connectee()) {
                    r.Abandon = Langue.T("liaison perdue pendant le contrôle de l'arrêt : allez vérifier que la monture ne bouge plus");
                } else if (!(derive <= seuil)) { // écrit ainsi, un « NaN » compte comme un échec
                    r.Mesures++;
                    r.PasArrete++;
                    r.Abandon = Langue.T("la monture bouge encore après l'interruption du test");
                    ArreterLesAxes(r);  // un second ordre : le premier s'est peut-être perdu
                } else {
                    r.Noter(Langue.T("Arret verifie apres l'interruption"));
                }
            } catch (Exception ex) {
                r.Abandon = Langue.T("arrêt impossible à vérifier : ") + ex.Message;
            }
            if (r.Abandon != "") { r.Noter(Langue.T("TEST INTERROMPU : ") + r.Abandon); }
        }

        /// <summary>
        /// Prend des photos en continu pendant le test, pour charger l'USB et
        /// l'alimentation comme pendant une vraie séance.
        /// </summary>
        private async Task BoucleCamera(double pose, Resultat r, CancellationToken jeton) {
            try {
                while (!jeton.IsCancellationRequested) {
                    await prendreUnePhoto(pose, jeton);
                    r.PhotosPrises++;
                }
            } catch (OperationCanceledException) {
                // arrêt normal en fin de test
            } catch (Exception ex) {
                r.Noter(Langue.T("Camera arretee sur erreur : ") + ex.Message);
            }
        }
    }
}
