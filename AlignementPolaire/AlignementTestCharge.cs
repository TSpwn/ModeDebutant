using NINA.Core.Enum;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Model;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Image.Interfaces;
using NINA.Plugin.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeDebutant.AlignementPolaire {

    /// <summary>Le test de charge de la monture.</summary>
    public partial class AlignementPolaireDockableVM {

        // ------------------------------------------------------------------
        // Test de charge de la monture (diagnostic d'alimentation)
        // ------------------------------------------------------------------

        public ICommand TestChargeCommand { get; }
        public ICommand TestChargeDurCommand { get; }
        public ICommand VerifierSuiviCommand { get; }
        public ICommand ArreterTestChargeCommand { get; }

        private CancellationTokenSource arretTestCharge;
        private bool testQuiBouge;  // false = simple mesure du suivi, rien à arrêter

        public bool TestChargeEnCours { get; private set; }
        public bool TestChargePasEnCours => !TestChargeEnCours;
        public string TestChargeEtape { get; private set; } = "";
        public string TestChargeVerdict { get; private set; } = "";
        public bool TestChargeVerdictVisible { get; private set; }
        public Brush CouleurTestCharge { get; private set; } = BrosseGris;

        private void ArreterTestCharge() {
            arretTestCharge?.Cancel();
        }

        /// <summary>TPPA se sert de la monture et de la caméra : tout autre
        /// mouvement ou toute autre photo fausserait l'alignement en cours.</summary>
        private bool AlignementOccupe => phase != Phase.Attente || demarrageEnCours || arretMontureEnCours;

        private static string AttendreLAlignement =>
            Langue.T("⚠ Un alignement est en cours : il se sert de la monture et de la caméra. Arrêtez-le ou terminez-le d'abord.");

        /// <summary>Pourquoi on ne peut pas tester la monture maintenant (« » = on peut).</summary>
        private string RefusDeTester() =>
            AlignementOccupe ? AttendreLAlignement
            : modeReglage ? Langue.T("⚠ La mise au point est en cours et se sert de la caméra. Terminez-la d'abord.")
            : occupation.Refus("alignement");

        /// <summary>
        /// Fait travailler les deux moteurs et regarde si la liaison tient.
        /// Une monture correctement alimentée obéit et s'arrête ; une monture
        /// sous-alimentée rate des ordres — en particulier l'ordre d'ARRÊT,
        /// ce qui la laisse partir en roue libre.
        /// </summary>
        private async Task LancerTestCharge(TestCharge.Options options) {
            // Le test et la vérification générale partagent le même jeton
            // d'arrêt : jamais les deux en même temps.
            if (TestChargeEnCours || VerificationEnCours) { return; }
            string refus = RefusDeTester();
            if (refus != "") {
                TestChargeVerdict = refus;
                CouleurTestCharge = BrosseOrange;
                TestChargeVerdictVisible = true;
                NotifierToutChange();
                return;
            }

            var monture = telescopeMediator.GetInfo();
            if (!monture.Connected) {
                TestChargeVerdict = Langue.T("⚠ La monture n'est pas connectée. Onglet Équipement > Monture, puis revenez.");
                CouleurTestCharge = BrosseOrange;
                TestChargeVerdictVisible = true;
                NotifierToutChange();
                return;
            }

            // N.I.N.A. ignore les ordres donnés à une monture parquée, ou dont
            // les axes ne se commandent pas : le test dirait « elle n'obéit pas ».
            string impossible = options.SuiviSeulement ? ""
                : monture.AtPark ? Langue.T("⚠ La monture est parquée (position repos) : elle ne bougera pas. Déparquez-la (Équipement > Monture, bouton « Unpark »), puis relancez le test.")
                : !monture.CanMovePrimaryAxis || !monture.CanMoveSecondaryAxis ? Langue.T("⚠ Cette monture ne permet pas de faire tourner ses axes un par un depuis l'ordinateur : ce test n'est pas possible avec elle.")
                : "";
            if (impossible != "") {
                TestChargeVerdict = impossible;
                CouleurTestCharge = BrosseOrange;
                TestChargeVerdictVisible = true;
                NotifierToutChange();
                return;
            }

            testQuiBouge = !options.SuiviSeulement;
            TestChargeEnCours = true;
            TestChargeVerdictVisible = false;
            TestChargeEtape = Langue.T("Démarrage…");
            NotifierToutChange();

            arretTestCharge = new CancellationTokenSource();
            try {
                // On fournit au test une façon de prendre une photo, sans qu'il
                // ait à connaître la caméra. null si elle n'est pas branchée.
                Func<double, System.Threading.CancellationToken, Task> photo = null;
                if (options.AvecCamera && cameraMediator.GetInfo().Connected) {
                    photo = async (pose, jeton) => {
                        var capture = new CaptureSequence(pose, CaptureSequence.ImageTypes.SNAPSHOT,
                            null, new NINA.Core.Model.Equipment.BinningMode(1, 1), 1);
                        await imagingMediator.CaptureAndPrepareImage(capture,
                            new PrepareImageParameters(false, false), jeton, null);
                    };
                }
                var test = new TestCharge(telescopeMediator, photo);
                var r = await test.Lancer(options, etape => {
                    TestChargeEtape = etape;
                    NotifierToutChange();
                }, arretTestCharge.Token);

                // --- Le verdict, en clair ---
                string v;
                if (options.SuiviSeulement) {
                    // Le sidéral vaut 15,04″/s. Une monture qui suit garde ses
                    // coordonnées : la dérive tombe à zéro. Une monture à
                    // l'arrêt voit sa position rapportée filer au sidéral.
                    double dsec = r.DeriveReposDegParSec * 3600;
                    if (!r.DeriveFiable) {
                        v = Langue.T("Mesure du suivi interrompue : aucun résultat. Relancez-la quand vous voulez.");
                        CouleurTestCharge = BrosseGris;
                    } else if (dsec < 3.0) {
                        v = Langue.T("✅ LE SUIVI FONCTIONNE") + Environment.NewLine
                          + Langue.T("Dérive de ") + dsec.ToString("0.0", CultureInfo.InvariantCulture)
                          + Langue.T("″/s : la monture tient sa position, elle accompagne bien le ciel.")
                          + Environment.NewLine + Environment.NewLine
                          + Langue.T("Vous pouvez lancer votre séance.");
                        CouleurTestCharge = BrosseVert;
                    } else if (dsec > 10.0) {
                        v = Langue.T("⛔ LE SUIVI N'EST PAS ACTIF") + Environment.NewLine
                          + Langue.T("Dérive de ") + dsec.ToString("0.0", CultureInfo.InvariantCulture)
                          + Langue.T("″/s, soit la vitesse sidérale : la monture est mécaniquement immobile ")
                          + Langue.T("pendant que le ciel tourne.")
                          + Environment.NewLine + Environment.NewLine
                          + Langue.T("Vos étoiles seront des traits et le plate solve échouera. ")
                          + Langue.T("Allez dans Équipement > Monture : déparquez-la (Unpark), mettez Tracking sur ")
                          + Langue.T("Sidereal, cliquez sur « Set tracking rate », puis relancez cette vérification.");
                        CouleurTestCharge = BrosseRouge;
                    } else {
                        v = Langue.T("⚠ SUIVI PARTIEL") + Environment.NewLine
                          + Langue.T("Dérive de ") + dsec.ToString("0.0", CultureInfo.InvariantCulture)
                          + Langue.T("″/s : la monture bouge, mais pas à la bonne vitesse.")
                          + Environment.NewLine + Environment.NewLine
                          + Langue.T("Vérifiez que le mode de suivi est bien « Sidereal » et non lunaire ou solaire.");
                        CouleurTestCharge = BrosseOrange;
                    }
                } else if (r.ArretsRefuses > 0) {
                    v = Langue.T("⛔ TEST INTERROMPU : LA MONTURE A REFUSÉ L'ORDRE D'ARRÊT") + Environment.NewLine
                      + r.Abandon
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("Le test s'est arrêté aussitôt et a redemandé l'arrêt des deux axes. Regardez la monture : ")
                      + Langue.T("si elle bouge encore, coupez son alimentation. Pistes : liaison série ou USB, pilote ASCOM, alimentation.");
                    CouleurTestCharge = BrosseRouge;
                } else if (r.Abandon != "" && r.PasArrete == 0) {
                    v = Langue.T("⛔ ARRÊT DE LA MONTURE NON VÉRIFIÉ") + Environment.NewLine
                      + r.Abandon
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("Regardez la monture : si elle bouge encore, coupez son alimentation.");
                    CouleurTestCharge = BrosseRouge;
                } else if (r.Mesures == 0) {
                    v = Langue.T("Test non réalisé.");
                    CouleurTestCharge = BrosseGris;
                } else if (r.PasArrete > 0) {
                    v = Langue.T("⛔ PROBLÈME CONFIRMÉ") + Environment.NewLine
                      + Langue.T("Un axe a continué de bouger APRÈS l'ordre d'arrêt (") + r.Abandon + ")."
                      + Environment.NewLine
                      + Langue.T("Le test s'est interrompu aussitôt, par sécurité, et a redemandé l'arrêt des deux axes.")
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("C'est exactement ce qui fait partir la monture n'importe où en pleine séance : l'ordre d'arrêt ")
                      + Langue.T("part, la monture l'accepte sans erreur, mais l'axe ne s'immobilise pas. ")
                      + Langue.T("Pistes, dans l'ordre : tension qui chute quand les moteurs tirent du courant, ")
                      + Langue.T("puis firmware de la monture, puis liaison série.");
                    CouleurTestCharge = BrosseRouge;
                } else if (r.PasBouge > 0) {
                    v = Langue.T("⛔ La monture n'a pas obéi") + Environment.NewLine
                      + r.PasBouge + Langue.T(" fois sur ") + r.Mesures + Langue.T(", un déplacement était commandé et ceci n'a pas bougé : ")
                      + string.Join(", ", r.AxesImmobiles.Select(TestCharge.NomAxe)) + "."
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("Regardez d'abord la mécanique : freins (clutches) desserrés, courroie détendue, vis de poulie. ")
                      + Langue.T("Puis l'alimentation.");
                    CouleurTestCharge = BrosseRouge;
                } else if (r.Deconnexions > 0 || r.Erreurs > 0) {
                    v = Langue.T("⚠ La liaison est instable") + Environment.NewLine
                      + r.Deconnexions + Langue.T(" coupure(s) et ") + r.Erreurs + Langue.T(" erreur(s) pendant le test.")
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("Les axes obéissent, mais la communication décroche. Pistes : câble USB, ")
                      + Langue.T("Latency Timer du port série, alimentation.");
                    CouleurTestCharge = BrosseOrange;
                } else {
                    v = Langue.T("✅ La monture tient la charge") + Environment.NewLine
                      + r.Mesures + Langue.T(" mesures : les deux axes ont bougé quand il le fallait, ")
                      + Langue.T("se sont arrêtés quand il le fallait, sans aucune coupure.")
                      + (r.PhotosPrises > 0 ? Langue.T("  Et ce, avec la caméra qui tournait en même temps (")
                            + r.PhotosPrises + Langue.T(" photos).") : "")
                      + Environment.NewLine + Environment.NewLine
                      + Langue.T("L'alimentation et la liaison ne sont pas en cause dans ces conditions.");
                    CouleurTestCharge = BrosseVert;
                }

                v += Environment.NewLine + Environment.NewLine
                   + Langue.T("Dérive au repos (référence) : ")
                   + (r.DeriveReposDegParSec * 3600).ToString("0.0", CultureInfo.InvariantCulture) + "″/s";
                if (r.Interrompu) { v += Environment.NewLine + Langue.T("(test interrompu avant la fin)"); }
                if (r.SuiviNonRemis) {
                    v += Environment.NewLine + Environment.NewLine
                       + Langue.T("Le suivi n'a pas été remis, par prudence : vérifiez la monture, puis cliquez sur « ▶ Remettre le suivi ».");
                }

                // Journal sur le Bureau, pour pouvoir l'envoyer et le relire
                try {
                    var chemin = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                        "test-monture-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
                    File.WriteAllLines(chemin, r.Journal);
                    v += Environment.NewLine + Langue.T("Journal : ") + Path.GetFileName(chemin) + Langue.T(" (sur le Bureau)");
                } catch (Exception ex) { /* pas de journal : ce n'est pas bloquant */ ErreurIgnoree.Noter("écrire le journal du test de la monture sur le Bureau", ex); }

                TestChargeVerdict = v;
                TestChargeVerdictVisible = true;
            } catch (Exception ex) {
                TestChargeVerdict = Langue.T("⚠ Le test a échoué : ") + ex.Message;
                CouleurTestCharge = BrosseOrange;
                TestChargeVerdictVisible = true;
            } finally {
                arretTestCharge?.Dispose();
                arretTestCharge = null;
                TestChargeEnCours = false;
                TestChargeEtape = "";
                NotifierToutChange();
            }
        }
    }
}
