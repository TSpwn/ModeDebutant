using NINA.Astrometry;
using NINA.Astrometry.Interfaces;
using NINA.Core.Enum;
using NINA.Core.Model.Equipment;
using NINA.Core.Utility;
using NINA.Core.Utility.Notification;
using NINA.Core.Utility.WindowService;
using NINA.Equipment.Interfaces;
using NINA.Equipment.Interfaces.Mediator;
using NINA.Equipment.Interfaces.ViewModel;
using NINA.Equipment.Model;
using NINA.Image.Interfaces;
using NINA.PlateSolving.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.Interfaces.Mediator;
using NINA.Sequencer.SequenceItem.Camera;
using NINA.Sequencer.SequenceItem.FilterWheel;
using NINA.Sequencer.SequenceItem.Imaging;
using NINA.Sequencer.SequenceItem.Platesolving;
using NINA.Sequencer.SequenceItem.Telescope;
using NINA.Sequencer.Trigger.MeridianFlip;
using NINA.Sequencer.Trigger.Platesolving;
using NINA.Sequencer.Utility;
using NINA.WPF.Base.Interfaces;
using NINA.WPF.Base.Interfaces.Mediator;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.ViewModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;

namespace ModeDebutant.Sequenceur {

    /// <summary>Le bilan de nuit (fichier HTML) et la remise à zéro de la session.</summary>
    public partial class SequenceurDockableVM {

        // ------------------------------------------------------------------
        // Le bilan de nuit : un fichier HTML enregistré à côté des photos
        // (stats de qualité, courbe de netteté, guide d'empilement Siril)
        // ------------------------------------------------------------------

        /// <summary>Chemin du bilan enregistré (vide = pas de bilan).</summary>
        public string BilanFichier { get; private set; } = "";

        public bool BilanDisponible => !string.IsNullOrEmpty(BilanFichier);

        public ICommand OuvrirBilanCommand { get; }

        private void OuvrirBilan() {
            if (string.IsNullOrEmpty(BilanFichier)) { return; }
            try {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(BilanFichier) { UseShellExecute = true });
            } catch (Exception ex) { ErreurIgnoree.Noter("ouvrir le bilan de nuit", ex); }
        }

        /// <summary>Retour du bouton « Générer le bilan maintenant ».</summary>
        public string MessageBilan { get; private set; } = "";

        public ICommand GenererBilanCommand { get; }

        /// <summary>
        /// Des photos sans une seule étoile (bouchon oublié, nuages) : le mot de
        /// la fin le dit, au lieu de laisser croire que tout est bon.
        /// </summary>
        private string PhrasePhotosVides {
            get {
                int vides;
                lock (verrouCarnet) { vides = carnetNuit.Count(n => n.Etoiles <= 0); }
                return vides == 0 ? "" : Langue.T("\n⚠ Aucune étoile sur ") + vides
                    + Langue.T(" de ces photos (bouchon resté en place ? nuages ?) : regardez-les avant de les assembler.");
            }
        }

        /// <summary>
        /// Bilan à la demande, même en pleine série (instantané provisoire) :
        /// il est écrit avec les chiffres du moment, puis ouvert directement.
        /// </summary>
        private void GenererBilanMaintenant() {
            int nbNotes;
            lock (verrouCarnet) { nbNotes = carnetNuit.Count; }
            int lights = CalibrationEnCours ? nbLightsFaits : Math.Max(PhotosFaites, nbNotes);
            int darks = darksEnCours ? PhotosFaites : nbDarksFaits;

            if (lights <= 0) {
                MessageBilan = Langue.T("Rien à raconter pour l'instant : aucune photo prise dans cette session.");
                RaisePropertyChanged(nameof(MessageBilan));
                return;
            }

            GenererBilanNuit(lights, darks);
            if (BilanDisponible) {
                MessageBilan = Langue.T("✅ Bilan enregistré et ouvert dans le navigateur.");
                OuvrirBilan();
            } else {
                MessageBilan = Langue.T("⚠ Impossible d'écrire le bilan (dossier d'images de N.I.N.A. introuvable ?).");
            }
            RaisePropertyChanged(nameof(MessageBilan));
        }

        // ------------------------------------------------------------------
        // « Nouvelle session » : remet à zéro toutes les DONNÉES de travail.
        // Les RÉGLAGES (pose, gain, interrupteurs, canal d'alertes...) sont
        // volontairement conservés : ce sont des préférences, pas des données.
        // ------------------------------------------------------------------

        public ICommand NouvelleSessionCommand { get; }

        private void NouvelleSession() {
            if (phase == Phase.EnCours) {
                Avertissement = Langue.T("⚠ Une série est en cours — arrêtez-la d'abord (bouton ARRÊTER) avant de remettre à zéro.");
                RaisePropertyChanged(nameof(Avertissement));
                return;
            }

            // La cible et ses recherches
            CibleTexte = "";
            Resultats.Clear();
            CibleChoisie = null;

            // Les images et verdicts de la dernière série
            DerniereImage = null;
            NbEtoilesTexte = "";
            VerdictPhoto = "";
            niveauVerdictPrecedent = 0;

            // Le carnet et le bilan de la nuit passée
            lock (verrouCarnet) {
                carnetNuit.Clear();
                hfrSerie.Clear();
                etoilesSerie.Clear();
            }
            dossierReel = "";
            ReinitialiserSurveillance();
            SuivrePrise(null);
            BilanFichier = "";
            MessageBilan = "";

            // Les compteurs et textes de série
            PhotosFaites = 0;
            nbPhotosTotal = 0;
            nbLightsFaits = 0;
            darksEnCours = false;
            arretDemande = false;
            NotesSerie = "";
            AttenteDarksTexte = "";
            OublierFlats();
            OublierMateriel();
            TitreBilan = "";
            ResumeBilan = "";
            Avertissement = "";
            MessageAlerteTel = "";
            soucisAffiches = "";

            phase = Phase.Preparation;
            // On remet à zéro au lieu de répondre aux darks ou aux flats : la
            // caméra, gardée froide pour eux, se réchauffe comme sur « Non merci »
            RechaufferSiDiffere();
            _ = ChargerMeteo(); // prévisions toutes fraîches
            MessageCible = Langue.T("🧹 Session remise à zéro — vos réglages (pose, gain, alertes…) sont conservés.");
            NotifierToutChange();
        }

        private void GenererBilanNuit(int nbLights, int nbDarks) {
            try {
                if (nbLights <= 0) { return; } // rien à raconter

                var dossier = profileService.ActiveProfile.ImageFileSettings.FilePath;
                if (string.IsNullOrWhiteSpace(dossier) || !System.IO.Directory.Exists(dossier)) { return; }

                // Les stats depuis le carnet de la nuit — sur une COPIE : une
                // photo peut être analysée (et ajoutée au carnet) pendant
                // qu'on écrit le bilan provisoire
                List<NotePhoto> carnet;
                lock (verrouCarnet) { carnet = carnetNuit.ToList(); }
                var analysees = carnet.Where(n => n.Etoiles > 0).ToList();
                int nbValidees = carnet.Count(n => n.Niveau == 0);
                int nbASurveiller = carnet.Count(n => n.Niveau == 1);
                int nbProblemes = carnet.Count(n => n.Niveau == 2);
                var hfrs = analysees.Where(n => !double.IsNaN(n.Hfr) && n.Hfr > 0).Select(n => n.Hfr).ToList();

                var duree = TimeSpan.FromMinutes(CalculsNuit.MinutesEntre(serieDebut, DateTime.Now));
                double heuresExposition = nbLights * poseSecondesEnCours / 3600.0;

                var html = new System.Text.StringBuilder();
                html.Append(Langue.T("<!DOCTYPE html><html lang='fr'><head><meta charset='utf-8'>"));
                html.Append(Langue.T("<title>Bilan de nuit — ") + Proprifier(nomCibleEnCours) + "</title>");
                html.Append(Langue.T("<style>body{font-family:Segoe UI,sans-serif;background:#14161a;color:#e8e8e8;max-width:760px;margin:24px auto;padding:0 16px}"));
                html.Append(Langue.T("h1{font-size:26px}h2{font-size:18px;margin-top:28px;border-bottom:1px solid #333;padding-bottom:4px}"));
                html.Append(".carte{background:#1e2128;border-radius:10px;padding:14px;margin:10px 0}");
                html.Append(".vert{color:#7bc67e}.orange{color:#f0a95a}.rouge{color:#e57373}");
                html.Append("table{border-collapse:collapse}td{padding:3px 14px 3px 0}");
                html.Append("code,pre{background:#0d0f12;border-radius:6px;padding:2px 6px}pre{padding:10px;overflow-x:auto}</style></head><body>");

                html.Append(Langue.T("<h1>🔭 Bilan de nuit — ") + Proprifier(nomCibleEnCours) + "</h1>");
                html.Append("<p>" + serieDebut.ToString(Langue.T("dddd d MMMM yyyy, HH\\hmm"), Langue.EnAnglais ? Langue.Culture : new CultureInfo("fr-FR"))
                    + " → " + DateTime.Now.ToString(Langue.FormatHeure) + " (" + FormatDuree(duree) + ")</p>");

                html.Append(Langue.T("<h2>📷 La récolte</h2><div class='carte'><table>"));
                html.Append(Langue.T("<tr><td>Photos</td><td><b>") + nbLights + "</b> × " + poseSecondesEnCours.ToString("0.#", Langue.Culture) + " s = <b>"
                    + (heuresExposition >= 1 ? heuresExposition.ToString("0.0", Langue.Culture) + " h" : (heuresExposition * 60).ToString("0") + Langue.T(" min"))
                    + Langue.T("</b> d'exposition totale</td></tr>"));
                if (nbDarks > 0) { html.Append(Langue.T("<tr><td>Darks</td><td><b>") + nbDarks + Langue.T("</b> (mêmes réglages) ✔</td></tr>")); }
                if (nbFlatsFaits > 0) { html.Append("<tr><td>Flats</td><td><b>" + nbFlatsFaits + "</b> ✔</td></tr>"); }
                if (gainEnCours >= 0) { html.Append(Langue.T("<tr><td>Gain</td><td>") + gainEnCours + "</td></tr>"); }
                html.Append("</table></div>");

                if (carnet.Count > 0) {
                    html.Append(Langue.T("<h2>⭐ Qualité (sur ") + carnet.Count + Langue.T(" photos analysées)</h2><div class='carte'><table>"));
                    html.Append(Langue.T("<tr><td class='vert'>✅ Validées</td><td><b>") + nbValidees + "</b></td></tr>");
                    html.Append(Langue.T("<tr><td class='orange'>⚠ À surveiller</td><td><b>") + nbASurveiller + "</b></td></tr>");
                    html.Append(Langue.T("<tr><td class='rouge'>❌ Sans étoiles</td><td><b>") + nbProblemes + "</b></td></tr>");
                    if (hfrs.Count > 0) {
                        html.Append(Langue.T("<tr><td>Netteté (HFR)</td><td>meilleure <b>") + hfrs.Min().ToString("0.00", Langue.Culture)
                            + Langue.T("</b> · moyenne ") + hfrs.Average().ToString("0.00", Langue.Culture)
                            + Langue.T(" · pire ") + hfrs.Max().ToString("0.00", Langue.Culture) + Langue.T(" (petit = net)</td></tr>"));
                    }
                    if (analysees.Count > 0) {
                        html.Append(Langue.T("<tr><td>Étoiles</td><td>en moyenne ") + analysees.Average(n => n.Etoiles).ToString("0") + Langue.T(" par photo</td></tr>"));
                    }
                    html.Append("</table></div>");
                }

                // La courbe de netteté de la nuit (un simple dessin SVG)
                if (hfrs.Count >= 3) {
                    double min = hfrs.Min(), max = hfrs.Max();
                    double plage = Math.Max(0.001, max - min);
                    var points = new System.Text.StringBuilder();
                    var serie = analysees.Where(n => !double.IsNaN(n.Hfr) && n.Hfr > 0).ToList();
                    for (int i = 0; i < serie.Count; i++) {
                        double x = 20 + i * 680.0 / Math.Max(1, serie.Count - 1);
                        double y = 20 + (serie[i].Hfr - min) / plage * 140.0;
                        points.Append(x.ToString("0.#", CultureInfo.InvariantCulture) + ","
                            + y.ToString("0.#", CultureInfo.InvariantCulture) + " ");
                    }
                    html.Append(Langue.T("<h2>📈 La netteté au fil de la nuit</h2><div class='carte'>"));
                    html.Append(Langue.T("<svg viewBox='0 0 720 180' style='width:100%'>"));
                    html.Append(Langue.T("<polyline points='") + points.ToString().Trim() + "' fill='none' stroke='#64b5f6' stroke-width='2'/>");
                    html.Append("<text x='4' y='24' fill='#7bc67e' font-size='12'>" + min.ToString("0.0", Langue.Culture) + "</text>");
                    html.Append("<text x='4' y='166' fill='#e57373' font-size='12'>" + max.ToString("0.0", Langue.Culture) + "</text>");
                    html.Append(Langue.T("</svg><p style='opacity:.6;font-size:13px'>Vers le haut = plus net. Si la courbe descend au fil des heures, pensez à refaire la mise au point en cours de nuit.</p></div>"));
                }

                html.Append(Langue.T("<h2>🧑‍🍳 Et maintenant : votre photo finie</h2><div class='carte'>"));
                html.Append(Langue.T("<p>Dans N.I.N.A., cliquez sur <b>Obtenir ma photo</b> : toutes vos images sont réunies en une seule, dans le dossier <code>")
                    + Proprifier(DossierNuit) + "</code>.</p>");
                if (nbFlatsFaits == 0) {
                    html.Append(Langue.T("<p style='opacity:.6;font-size:13px'>Pas de darks cette nuit ? OSC Studio prend ceux de sa ")
                        + Langue.T("bibliothèque s'ils ont les mêmes réglages. Des flats en fin de nuit (sans toucher à la mise au point) ")
                        + Langue.T("corrigeraient le vignettage.</p>"));
                } else if (nbDarks == 0) {
                    html.Append("<p style='opacity:.6;font-size:13px'>" + Langue.T("Pas de darks cette nuit ? OSC Studio prend ceux de sa bibliothèque s'ils ont les mêmes réglages.") + "</p>");
                }
                html.Append("</div></body></html>");

                // Nom de fichier propre : « Bilan 2026-07-19 M 31.html »
                var nomFichier = "Bilan " + serieDebut.ToString("yyyy-MM-dd HHmm") + " " + nomCibleEnCours + ".html";
                foreach (var c in System.IO.Path.GetInvalidFileNameChars()) { nomFichier = nomFichier.Replace(c, '_'); }
                var chemin = System.IO.Path.Combine(dossier, nomFichier);
                System.IO.File.WriteAllText(chemin, html.ToString(), System.Text.Encoding.UTF8);

                BilanFichier = chemin;
                RaisePropertyChanged(nameof(BilanFichier));
                RaisePropertyChanged(nameof(BilanDisponible));
            } catch (Exception ex) {
                // Le bilan est un bonus : s'il échoue, la nuit reste réussie
                ErreurIgnoree.Noter("écrire le bilan de nuit", ex);
            }
        }

        /// <summary>Échappe les caractères spéciaux HTML.</summary>
        private static string Proprifier(string texte) {
            return (texte ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}
