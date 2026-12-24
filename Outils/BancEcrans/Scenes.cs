using ModeDebutant;
using ModeDebutant.Sequenceur;
using ModeDebutant.Soiree;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Genre = ModeDebutant.Sequenceur.ApercuCible.Genre;

namespace BancEcrans {

    /// <summary>
    /// Les états à photographier. Chaque méthode met les vrais cerveaux des
    /// écrans dans une situation (« pendant la série », « monture débranchée »…).
    /// </summary>
    internal class Scenes {

        private readonly Decor decor;
        private readonly string sortie, langue, filtre;
        private readonly bool bascule;
        private int photos, echecs;

        public Scenes(Decor decor, string sortie, string langue, string filtre, bool bascule) {
            this.bascule = bascule;
            this.decor = decor; this.sortie = sortie; this.langue = langue; this.filtre = filtre;
        }

        private ModeDebutant.AlignementPolaire.AlignementPolaireDockableVM Al => decor.Alignement;
        private SequenceurDockableVM Seq => decor.Sequenceur;
        private SoireeVM Soir => decor.Soiree;
        private static string T(string francais) => Langue.T(francais);
        private static string Selon(string francais, string anglais) => Langue.EnAnglais ? anglais : francais;

        // ------------------------------------------------------------------
        // Les situations
        // ------------------------------------------------------------------

        private void Lieu(double latitude, double longitude) {
            decor.Profil.AstrometrySettings.Latitude = latitude; decor.Profil.AstrometrySettings.Longitude = longitude;
        }

        // Un N.I.N.A. tout neuf : pas de lieu, donc pas d'heures de nuit
        private void SansLieu() { Etape1(); Lieu(0, 0); }
        private void SansLieuVolet() { SansLieu(); Decor.Forcer(Soir, "MaterielOuvert", true); }
        private void SansLieuEchec() {
            SansLieuVolet();
            Decor.Forcer(Al, "MessagePosition", T("⚠ Localisation impossible (pas d'Internet ? service indisponible ?). Utilisez « Modifier à la main ».")); Decor.Forcer(Al, "ModificationPositionOuverte", true);
        }

        private void Base() {
            Lieu(45, -72); Decor.Forcer(Al, "MessagePosition", ""); Decor.Forcer(Al, "ModificationPositionOuverte", false);
            decor.Camera.Connected = true; decor.Camera.Name = "Caméra de démonstration"; decor.Camera.XSize = 4144; decor.Camera.YSize = 2822; decor.Camera.PixelSize = 3.76;
            if (Langue.EnAnglais) { decor.Camera.Name = "Demo camera"; }
            decor.Monture.Connected = true; decor.Monture.Name = Selon("Monture de démonstration", "Demo mount");
            decor.Monture.CanPark = true; decor.Monture.AtPark = false; decor.Monture.TrackingEnabled = true; decor.Monture.Azimuth = 328.4; decor.Monture.Altitude = 24.6;
            decor.Guidage.Connected = false;

            Decor.Forcer(Al, "phase", "Attente"); Decor.Forcer(Al, "modeReglage", false);
            Decor.Forcer(Al, "MiseAuPointFaiteLe", null); Decor.Forcer(Al, "AlignementTermineLe", null);
            Decor.Forcer(Al, "Avertissement", ""); Decor.Forcer(Al, "SuiviCoupeTexte", ""); Decor.Forcer(Al, "BoutonSuiviVisible", false);
            Decor.Forcer(Al, "DerniereImage", decor.PhotoEtoiles); Decor.Forcer(Al, "NbEtoilesTexte", "⭐ 148" + T(" étoiles"));
            Decor.Forcer(Al, "PositionTexte", "45° N  ·  72° " + Selon("O", "W")); Decor.Forcer(Al, "VilleTexte", Selon("Observatoire de démonstration", "Demo observatory"));
            Decor.Forcer(Al, "PositionNonReglee", false);
            Decor.Forcer(Al, "MonturePositionTexte", T("Az ") + Selon("328,4", "328.4") + T("°  ·  Haut ") + Selon("24,6°", "24.6°"));
            Decor.Forcer(Al, "MontureEtatTexte", T("✓ immobile, suivi actif (elle compense la Terre, c'est normal)"));
            Decor.Forcer(Al, "CouleurMonture", Decor.Brosse(46, 125, 50));

            Decor.Forcer(Seq, "phase", "Preparation"); Decor.Forcer(Seq, "darksEnCours", false); Decor.Forcer(Seq, "pointageEnCours", false);
            Decor.Forcer(Seq, "Avertissement", ""); Decor.Forcer(Seq, "AlerteBlocage", ""); Decor.Forcer(Seq, "arretDemande", false);
            Decor.Forcer(Seq, "MessageSecurite", ""); Decor.Forcer(Seq, "EtapePointage", "");
            Decor.Forcer(Seq, "MessageCible", ""); Decor.Forcer(Seq, "BilanFichier", "");
            Decor.Forcer(Seq, "DitherActif", false);
            Seq.AlerteTelActive = false; Seq.CibleTexte = ""; Seq.Resultats.Clear(); Seq.CibleChoisie = null;
            Decor.Forcer(Seq, "DerniereImage", null); Decor.Forcer(Seq, "NbEtoilesTexte", ""); Decor.Forcer(Seq, "VerdictPhoto", "");
            Decor.Forcer(Seq, "MeteoTexte", T("Ciel dégagé de ") + 21 + T(" h à ") + 3 + T(" h, nuageux le reste de la nuit."));
            Decor.Forcer(Seq, "MeteoFrise", "20h ☆  21h ★  22h ★  23h ★  00h ★  01h ★  02h ★  03h ☆  04h ☁  05h ☁☁" + T("\n★ dégagé · ☆ voilé · ☁ nuageux · ☁☁ couvert"));
            Photo(false, "", "Neutre");
            var minuit = DateTime.Today.AddHours(12);
            Decor.Forcer(Seq, "previsionsNuages", Enumerable.Range(0, 30).Select(i => Tuple.Create(minuit.AddHours(i), i < 6 ? 45 : i < 15 ? 5 + i : i < 17 ? 60 : 90)).ToList());

            ((HashSet<int>)typeof(SoireeVM).GetField("passees", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(Soir)).Clear();
            foreach (var nom in new[] { "cibleValidee", "ciblePointee" }) { Decor.Forcer(Soir, nom, null); }
            foreach (var nom in new[] { "pointageVu", "connexionEnCours", "reglagesOuverts", "rangementEnCours", "rangementFait", "parcageRate", "parcageEnCours" }) { Decor.Forcer(Soir, nom, false); }
            Decor.Forcer(Soir, "echecConnexion", ""); Decor.Forcer(Soir, "choixOuvert", ""); Decor.Forcer(Soir, "etapeChoisie", 0);
            foreach (var nom in new[] { "ReglagesFenetreOuverts", "MaterielOuvert" }) { Decor.Forcer(Soir, nom, false); }
        }

        private void MiseAuPointFaite() { Decor.Forcer(Al, "MiseAuPointFaiteLe", DateTime.Now); Decor.Forcer(Al, "MeilleurHfrMiseAuPoint", 1.84); }
        private void AlignementFait() { MiseAuPointFaite(); Decor.Forcer(Al, "AlignementTermineLe", DateTime.Now); Decor.Forcer(Al, "ErreurFinaleAlignement", 1.7); }

        public void Etape1() {
            Base();
            decor.Camera.Connected = false; decor.Monture.Connected = false;
            decor.Profil.CameraSettings.Id = "demo-camera"; decor.Profil.CameraSettings.LastDeviceName = Selon("Caméra de démonstration", "Demo camera");
            decor.Profil.TelescopeSettings.Id = "demo-monture"; decor.Profil.TelescopeSettings.LastDeviceName = Selon("Monture de démonstration", "Demo mount");
        }

        private void Etape1Echec() {
            Etape1();
            Decor.Forcer(Soir, "echecConnexion", T("Pas de réponse de ") + T("la caméra") + T(". Vérifiez le câble USB et l'alimentation, puis recliquez. ")
                + T("Si ce n'est pas le bon appareil qui est affiché, cliquez sur « Changer » dans sa tuile."));
        }

        private void Etape1Liste() {
            Etape1();
            Decor.Forcer(Soir, "choixOuvert", "camera");
            Soir.Appareils.Clear();
            foreach (var (nom, famille) in new[] { (Selon("Caméra de démonstration", "Demo camera"), "SVBONY"), (Selon("Caméra de guidage", "Guide camera"), "ASCOM"), ("N.I.N.A. Simulator Camera", "N.I.N.A.") }) {
                Soir.Appareils.Add(new AppareilPropose(nom, nom, famille));
            }
            Decor.Forcer(Soir, "appareilChoisi", Soir.Appareils[0]);
        }

        private void Etape2() { Base(); }

        private void Etape2Reglage() {
            Base();
            Decor.Forcer(Al, "modeReglage", true);
            Decor.Forcer(Al, "HfrGeantTexte", Selon("2,41", "2.41")); Decor.Forcer(Al, "TendanceFleche", "↘");
            Decor.Forcer(Al, "TendanceTexte", T("Ça s'améliore — continuez DANS LE MÊME SENS, par petites touches."));
            Decor.Forcer(Al, "CouleurTendance", Decor.Brosse(46, 125, 50));
            Decor.Forcer(Al, "ReglageInfoTexte", "⭐ 86" + T(" étoiles") + "   ·   " + Selon("meilleur : 2,41", "best: 2.41") + Environment.NewLine + T("Dernières photos : ") + Selon("4,9 → 4,1 → 3,3 → 2,8 → 2,4", "4.9 → 4.1 → 3.3 → 2.8 → 2.4"));
        }

        private void Etape3() { Base(); MiseAuPointFaite(); }
        private void Etape3Options() { Etape3(); Decor.Forcer(Soir, "reglagesOuverts", true); }

        private void Etape3Mesure() { Etape3(); Decor.Forcer(Al, "phase", "Mesure"); Decor.Forcer(Al, "DetailTechnique", Selon("Photo 2 sur 3 : reconnaissance du ciel…", "Photo 2 of 3: recognising the sky…")); }

        private void Etape3Vis() {
            Etape3(); Decor.Forcer(Al, "phase", "Ajustement");
            Decor.Appeler(Al, "MettreAJourConsignes", 42.0 / 60, -13.1 / 60, 44.0 / 60);
            Decor.Forcer(Al, "FraicheurTexte", "🟢 " + Selon("mesuré il y a 3 s", "measured 3 s ago"));
            Decor.Forcer(Al, "CouleurFraicheur", Decor.Brosse(129, 199, 132));
        }

        private void Etape3Reussi() { Etape3Vis(); Decor.Appeler(Al, "MettreAJourConsignes", 9.4 / 60, -3.1 / 60, 9.9 / 60); }

        private void Etape3SuiviCoupe() {
            Etape3(); decor.Monture.TrackingEnabled = false;
            Decor.Forcer(Al, "SuiviCoupeTexte", Selon("⚠ Le suivi de la monture est coupé : les étoiles vont filer. Remettez-le avant de photographier.", "⚠ The mount's tracking is off: stars will trail. Turn it back on before taking photos."));
            Decor.Forcer(Al, "BoutonSuiviVisible", true);
            Decor.Forcer(Al, "MontureEtatTexte", T("■ immobile, suivi coupé")); Decor.Forcer(Al, "CouleurMonture", Decor.Brosse(230, 145, 10));
        }

        private void Etape4() { Base(); AlignementFait(); }

        public void Etape4Liste() {
            Etape4();
            string visible = Selon("visible maintenant", "visible now");
            // Hauteurs calculées (scripts/hauteurs.py) pour le 14 octobre 2026 à 22 h 41, à 45° nord et 72° ouest
            foreach (var (nom, mag, haut, mieux, heure, genre) in new[] {
                (Selon("M31 — Galaxie d'Andromède", "M31 — Andromeda Galaxy"), "3.4", 76, 86, "00", Genre.Galaxie),
                ("NGC 281 — Pac-Man", "7.4", 72, 78, "00", Genre.Nebuleuse),
                (Selon("M33 — Galaxie du Triangle", "M33 — Triangulum Galaxy"), "5.7", 62, 76, "01", Genre.Galaxie),
                (Selon("M45 — Les Pléiades", "M45 — Pleiades"), "1.6", 34, 69, "03", Genre.Amas),
                ("NGC 7000 — " + Selon("Nébuleuse de l'Amérique du Nord", "North America Nebula"), "4.0", 64, 64, "22", Genre.Nebuleuse),
                ("IC 1396 — " + Selon("Trompe d'Éléphant", "Elephant's Trunk"), "3.5", 69, 69, "22", Genre.Nebuleuse) }) {
                Seq.Resultats.Add(Decor.Cible(nom, nom + T("  ·  magnitude ") + Selon(mag.Replace('.', ','), mag) + "  ·  " + visible + "  ·  " + Selon("remplit bien votre champ", "fits your frame nicely"),
                    haut + T("° de haut") + " · " + Selon("au mieux ", "at best ") + mieux + T("° vers ") + heure + "h", genre));
            }
            Seq.CibleChoisie = Seq.Resultats[0];
            Seq.CibleTexte = "M31";
            Decor.Forcer(Seq, "MessageCible", T("Cliquez sur un objet dans la liste, puis sur « Pointer le télescope »."));
        }

        private void Etape4Ciel() { Etape4(); Seq.FenetreCielActive = true; Decor.Forcer(Soir, "reglagesOuverts", true); }

        private void Etape4Pointage() { Etape4Liste(); Decor.Forcer(Seq, "pointageEnCours", true); Decor.Forcer(Seq, "MessageCible", Selon("Le télescope se déplace vers M31…", "The telescope is moving to M31…")); Decor.Forcer(Seq, "EtapePointage", Selon("Photo du ciel pour vérifier (essai 1 sur 3, pose de 2 s)", "Sky photo to check (try 1 of 3, 2 s exposure)")); }

        private void Etape5() {
            Etape4Liste();
            var cible = Seq.CibleChoisie;
            Seq.NbPhotosTexte = "60"; Seq.PoseSecondesTexte = "30";
            Decor.Forcer(Soir, "cibleValidee", cible);
        }

        private void Etape5Alerte() {
            Etape5(); Seq.DitherActif = true;
            Decor.Forcer(Seq, "Avertissement", "⚠ " + Selon("Pas de guideur connecté : le dithering sera ignoré.", "No guider connected: dithering will be skipped.")
                + "\n" + Selon("Recliquez sur « LANCER QUAND MÊME » pour confirmer.", "Click “START ANYWAY” again to confirm."));
            Decor.Forcer(Seq, "soucisAffiches", "guideur");      // le bouton dit alors « Lancer quand même »
        }

        private void Etape5Reglages() { Etape5(); Decor.Forcer(Soir, "reglagesOuverts", true); }

        public void SerieEnCours() { Serie(37); }

        private void Serie(int faites) {
            Etape5();
            Decor.Forcer(Seq, "phase", "EnCours"); Decor.Forcer(Seq, "nbPhotosTotal", 60); Decor.Forcer(Seq, "PhotosFaites", faites); Decor.Forcer(Seq, "poseSecondesEnCours", 30.0);
            Decor.Forcer(Seq, "cadenceSecondes", 38.0); Decor.Forcer(Seq, "serieDebut", DateTime.Now.AddMinutes(-24)); Decor.Forcer(Seq, "nomCibleEnCours", Seq.CibleChoisie?.Nom ?? "");
            Decor.Forcer(Seq, "dernierePhotoLe", DateTime.Now); Decor.Forcer(Seq, "derniereActiviteLe", DateTime.Now);
            Decor.Forcer(Seq, "DerniereImage", decor.PhotoCiel); Decor.Forcer(Seq, "VerdictPhoto", T("✅ Photo validée")); Decor.Forcer(Seq, "CouleurVerdict", Decor.Brosse(46, 125, 50));
            Decor.Forcer(Seq, "NbEtoilesTexte", "⭐ 214" + T(" étoiles") + T("   ·   Mise au point (HFR) : ") + Selon("1,9", "1.9") + T(" (petit = net)"));
            Decor.Forcer(Seq, "NotesSerie", Selon("Centrage au départ · passage du méridien géré", "Centred at the start · meridian flip handled"));
        }

        /// <summary>La série attend que les nuages passent, et s'arrêtera quand la cible sortira de la fenêtre.</summary>
        private void SeriePause() {
            Serie(37);
            Decor.Forcer(Seq, "MessageSecurite", Selon("⏸ Série en pause : nuages. Nouvel essai dans 2 min.", "⏸ Series paused: clouds. Next try in 2 min."));
            Decor.Forcer(Seq, "TempsRestantTexte", Selon("Il reste environ 4 min (fin vers 22h45, quand la cible sortira de votre fenêtre)", "About 4 min left (ending around 22:45, when the target leaves your window)"));
        }

        /// <summary>Des photos sans une seule étoile depuis le début.</summary>
        private void SerieNoires() {
            Serie(37);
            Decor.Forcer(Seq, "MessageSecurite", Selon("⚠ Aucune étoile depuis le début de la série : bouchon retiré ? mise au point faite ?", "⚠ No star since the series started: is the cap off? is it in focus?"));
        }

        private void SerieAlerte() {
            Serie(37);
            Decor.Forcer(Seq, "AlerteBlocage", T("⚠ Aucune nouvelle photo depuis ") + "6" + T(" minutes. ") + Selon("Regardez si la caméra est toujours branchée.", "Check that the camera is still plugged in."));
            Decor.Forcer(Seq, "VerdictPhoto", T("⚠ Beaucoup moins d'étoiles que tout à l'heure — nuages ou buée ?")); Decor.Forcer(Seq, "CouleurVerdict", Decor.Brosse(230, 145, 10));
        }

        private void AttenteDarks() {
            Serie(60); Decor.Forcer(Seq, "phase", "AttenteDarks");
            Decor.Forcer(Seq, "TitreAttenteDarks", T("✅ Photos terminées !"));
            Decor.Forcer(Seq, "AttenteDarksTexte", T("Vos ") + 60 + T(" photos de « ") + "M31" + T(" » sont dans la boîte. ") + T("Avant de ranger : les darks ! Couvrez le télescope (bouchon sur le tube), puis lancez."));
        }

        private void Darks() {
            Serie(6); Decor.Forcer(Seq, "darksEnCours", true); Decor.Forcer(Seq, "nbPhotosTotal", 15); Decor.Forcer(Seq, "nbLightsFaits", 60);
            Decor.Forcer(Seq, "DerniereImage", null); Decor.Forcer(Seq, "NbEtoilesTexte", ""); Decor.Forcer(Seq, "VerdictPhoto", "");
        }

        private void Fin() {
            Traitement(false, false);
            Serie(60); Decor.Forcer(Seq, "phase", "Terminee"); Decor.Forcer(Seq, "nbLightsFaits", 60);
            Decor.Forcer(Seq, "TitreBilan", T("✅ Série terminée !"));
            Decor.Forcer(Seq, "ResumeBilan", 60 + T(" photos de ") + "30" + T(" s sont dans la boîte. Bravo !"));
            Decor.Forcer(Seq, "CouleurBilan", Decor.Brosse(46, 125, 50));
            Decor.Forcer(Seq, "BilanFichier", Path.Combine(Path.GetTempPath(), "bilan-demo.html"));
        }

        // « Obtenir ma photo », après la série
        private void Photo(bool enCours, string message, string ton) {
            var t = Seq.Traitement;
            Decor.Forcer(t, "EnCours", enCours); Decor.Forcer(t, "Etape", enCours ? Selon("Toutes les photos réunies en une seule", "Combining all the photos into one") : ""); Decor.Forcer(t, "Pourcent", enCours ? 46 : 0);
            Decor.Forcer(t, "Avancement", enCours ? "46 % · 3 min" : "");
            Decor.Forcer(t, "Message", T(message)); Decor.Forcer(t, "Ton", ton); Decor.Forcer(t, "Detail", "");
            Decor.Forcer(t, "CheminImage", ""); Decor.Forcer(t, "Image", null); Decor.Forcer(t, "SirilManque", false);
            Decor.Prevenir(t);
        }
        private void PhotoEnCours() { Fin(); Photo(true, "", "Neutre"); }
        private void PhotoPrete() {
            Fin(); Photo(false, "Votre photo est prête !", "Ok");
            Decor.Forcer(Seq.Traitement, "Image", decor.PhotoEtoiles); Decor.Forcer(Seq.Traitement, "CheminImage", Path.Combine(Path.GetTempPath(), "M31.jpg"));
            Decor.Prevenir(Seq.Traitement);
        }
        private void PhotoSansSiril() {
            Fin(); Photo(false, "Il manque un logiciel gratuit, Siril : c'est lui qui assemble les photos. Installez-le depuis siril.org, puis revenez cliquer ici.", "Attention");
            Decor.Forcer(Seq.Traitement, "SirilManque", true); Decor.Prevenir(Seq.Traitement);
        }

        /// <summary>Le bloc « Obtenir ma photo » : au repos, au travail, puis l'image finie.</summary>
        private void Traitement(bool enCours, bool prete) {
            var t = Seq.Traitement;
            Decor.Forcer(t, "EnCours", enCours); Decor.Forcer(t, "Pourcent", enCours ? 42 : 0);
            Decor.Forcer(t, "Etape", enCours ? T("On aligne vos photos les unes sur les autres…") : "");
            Decor.Forcer(t, "CheminImage", prete ? "photo.png" : ""); Decor.Forcer(t, "Image", prete ? decor.PhotoCiel : null);
            Decor.Prevenir(t);
        }
        private void FinApres() { Fin(); Decor.Appeler(Soir, "Rafraichir"); Decor.Forcer(Soir, "etapeChoisie", 5); }
        private void FinApresPrete() { FinApres(); Traitement(false, true); }
        private void FinTravail() { Fin(); Traitement(true, false); }
        private void FinPrete() { Fin(); Traitement(false, true); }
        private void FinRangee() { Fin(); decor.Camera.Connected = false; decor.Monture.Connected = false; Decor.Forcer(Soir, "rangementFait", true); Decor.Forcer(Soir, "etapeChoisie", 6); }

        private void ReglagesFenetre() { Etape2(); Decor.Forcer(Soir, "ReglagesFenetreOuverts", true); }
        private void ReglagesAlertes() {
            ReglagesFenetre();
            // Un nom d'exemple : jamais un vrai canal sur une capture
            Seq.CanalNtfy = "nina-debutant-exemple"; Seq.AlerteTelActive = true;
            Decor.Prevenir(Seq);
        }
        private void Materiel() { Etape5Alerte(); Etape3SuiviCoupe(); Etape5(); Decor.Forcer(Seq, "Avertissement", ""); Decor.Forcer(Seq, "soucisAffiches", ""); Decor.Forcer(Soir, "MaterielOuvert", true); }

        // ------------------------------------------------------------------
        // La séance photo
        // ------------------------------------------------------------------

        public int Photographier() {
            Decor.Forcer(Soir, "animations", false);

            var fenetre = new (string nom, Action etat)[] {
                ("1-connexion", Etape1), ("1-connexion-echec", Etape1Echec), ("1-appareils", Etape1Liste),
                ("2-nettete", Etape2), ("2-nettete-reglage", Etape2Reglage),
                ("3-alignement", Etape3), ("3-alignement-options", Etape3Options), ("3-alignement-mesure", Etape3Mesure), ("3-alignement-vis", Etape3Vis), ("3-alignement-reussi", Etape3Reussi), ("3-suivi-coupe", Etape3SuiviCoupe),
                ("4-cible", Etape4), ("4-cible-liste", Etape4Liste), ("4-cible-ciel", Etape4Ciel), ("4-cible-pointage", Etape4Pointage),
                ("5-serie-reglages", Etape5), ("5-serie-alerte", Etape5Alerte), ("5-serie-plus", Etape5Reglages), ("5-serie-en-cours", SerieEnCours), ("5-serie-blocage", SerieAlerte), ("5-serie-pause", SeriePause), ("5-serie-noires", SerieNoires),
                ("6-attente-darks", AttenteDarks), ("6-darks", Darks), ("5-apres", FinApres), ("5-apres-photo-prete", FinApresPrete), ("6-fin", Fin), ("6-fin-travail", FinTravail), ("6-fin-photo-prete", FinPrete), ("6-fin-rangee", FinRangee),
                ("lieu-absent", SansLieu), ("lieu-absent-volet", SansLieuVolet), ("lieu-absent-echec", SansLieuEchec), ("reglages", ReglagesFenetre), ("reglages-alertes", ReglagesAlertes), ("materiel", Materiel)
            };
            bool nuitPossible = typeof(SoireeVM).GetProperty("VisionNuit") != null;
            foreach (var (nom, etat) in fenetre) {
                foreach (bool nuit in nuitPossible ? new[] { false, true } : new[] { false }) {
                    foreach (var (l, h) in new[] { (1186, 773), (1000, 640), (900, 560), (1600, 900) }) {
                        // Toutes les tailles pour les écrans clés, la taille normale pour les autres
                        bool cle = nom is "1-connexion" or "3-alignement-vis" or "4-cible-liste" or "5-serie-plus" or "5-serie-en-cours" or "6-fin" or "lieu-absent" or "lieu-absent-volet";
                        if (l != 1186 && (!cle || nuit)) { continue; }
                        string fichier = "soiree-" + nom + (l == 1186 ? "" : "-" + l) + (nuit ? "-nuit" : "");
                        if (!Voulu(fichier)) { continue; }
                        Essayer(fichier, () => PhotoFenetre(fichier, etat, l, h, nuit));
                    }
                }
            }

            // Les mêmes écrans au crépuscule, puis dans les deux autres ambiances
            foreach (string suite in new[] { "-soir", "-galerie", "-atlasnoir", "-atlas" }) {
                foreach (var (nom, etat) in fenetre) {
                    string f = "soiree-" + nom + suite;
                    if (Voulu(f)) { Essayer(f, () => PhotoFenetre(f, etat, 1186, 773, false)); }
                }
            }

            foreach (var (nom, etat) in new (string, Action)[] { ("etape", Etape4Liste), ("serie", SerieEnCours), ("alerte", SerieAlerte), ("fin", Fin) }) {
                foreach (bool nuit in new[] { false, true }) {
                    string f = "pastille-" + nom + (nuit ? "-nuit" : "");
                    if (Voulu(f)) { Essayer(f, () => PhotoPastille(f, etat, nuit)); }
                }
            }

            var panneauSeq = new (string, Action)[] { ("preparation", Etape5), ("preparation-vide", Etape4), ("en-cours", SerieEnCours), ("en-cours-alerte", SerieAlerte), ("attente-darks", AttenteDarks), ("fin", Fin),
                ("fin-photo-prete", FinPrete), ("photo-en-cours", PhotoEnCours), ("photo-prete", PhotoPrete), ("photo-sans-siril", PhotoSansSiril) };
            var panneauAl = new List<(string, Action)>();
            for (int i = 0; i < 5; i++) { int n = i; panneauAl.Add(("onglet-" + (i + 1), () => { Etape3(); Al.OngletIndex = n; Controles(); })); }
            panneauAl.Add(("suivi-coupe", () => { Etape3SuiviCoupe(); Al.OngletIndex = 2; }));
            panneauAl.Add(("reglage", Etape2Reglage)); panneauAl.Add(("mesure", Etape3Mesure)); panneauAl.Add(("vis", Etape3Vis));

            foreach (var theme in new[] { "Dark", "Light" }) {
                foreach (int largeur in new[] { 350, 480 }) {
                    if (largeur != 350 && theme != "Dark") { continue; }
                    string suite = "-" + theme.ToLowerInvariant() + "-" + largeur;
                    foreach (var (nom, etat) in panneauSeq) {
                        string f = "sequenceur-" + nom + suite;
                        if (Voulu(f)) { Essayer(f, () => PhotoPanneau(f, etat, Seq, "ModeDebutant.Sequenceur.SequenceurDockableVM_Dockable", largeur, theme)); }
                    }
                    foreach (var (nom, etat) in panneauAl) {
                        string f = "alignement-" + nom + suite;
                        if (Voulu(f)) { Essayer(f, () => PhotoPanneau(f, etat, Al, "ModeDebutant.AlignementPolaire.AlignementPolaireDockableVM_Dockable", largeur, theme)); }
                    }
                }
                string o = "options-" + theme.ToLowerInvariant();
                if (Voulu(o)) { Essayer(o, () => PhotoPanneau(o, Base, new object(), "Beginner Mode_Options", 760, theme)); }
            }
            Console.WriteLine(langue + " : " + photos + " images, " + echecs + " échecs");
            return echecs == 0 ? 0 : 1;
        }

        private void Controles() {
            Al.Controles.Clear();
            Al.Controles.Add(new ModeDebutant.AlignementPolaire.Controle(Selon("Caméra", "Camera"), ModeDebutant.AlignementPolaire.NiveauControle.Ok, Selon("connectée, une photo test a été prise", "connected, a test photo was taken")));
            Al.Controles.Add(new ModeDebutant.AlignementPolaire.Controle(Selon("Monture", "Mount"), ModeDebutant.AlignementPolaire.NiveauControle.Ok, Selon("connectée, suivi actif", "connected, tracking on")));
            Al.Controles.Add(new ModeDebutant.AlignementPolaire.Controle(Selon("Netteté", "Focus"), ModeDebutant.AlignementPolaire.NiveauControle.Attention, Selon("à refaire : étoiles un peu grosses", "to redo: stars a bit large")));
            Decor.Forcer(Al, "VerificationBilan", Selon("Presque prêt : une chose à revoir.", "Almost ready: one thing to check."));
            Decor.Forcer(Al, "VerificationBilanVisible", true); Decor.Forcer(Al, "CouleurVerification", Decor.Brosse(230, 145, 10));
        }

        private bool Voulu(string fichier) => filtre == null || filtre.Split(',').Any(f => fichier.Contains(f, StringComparison.OrdinalIgnoreCase));

        // « 1/3 » : ce programme-ci fait une image sur trois, en commençant par la deuxième
        private readonly int[] part = (Environment.GetEnvironmentVariable("BANC_PART") ?? "0/1").Split('/').Select(int.Parse).ToArray();
        private int rang;
        // --echelle 2 : des images deux fois plus fines (vitrine, vidéos)
        private readonly double echelle = Environment.GetCommandLineArgs().Contains("--echelle") ? double.Parse(Environment.GetCommandLineArgs()[Array.IndexOf(Environment.GetCommandLineArgs(), "--echelle") + 1]) : 1;

        private void Essayer(string fichier, Action photo) {
            if (rang++ % part[1] != part[0]) { return; }
            try { photo(); photos++; } catch (Exception ex) { echecs++; Console.WriteLine("ÉCHEC " + fichier + " : " + ex.GetBaseException()); }
        }

        private bool crepuscule;   // les vues « -soir » : 18 h 52, le ciel encore orange

        /// <summary>22 h 41, le 14 octobre 2026 : une heure fixe, pour des images comparables.</summary>
        private void FigerHeure() {
            Decor.Forcer(Soir, "HeureTexte", "22:41"); Decor.Forcer(Soir, "DateTexte", Selon("mercredi 14 octobre", "Wednesday 14 October"));
            var midi = DateTime.Today.AddHours(12);
            Decor.Forcer(Soir, "DebutBarre", midi); Decor.Forcer(Soir, "Maintenant", midi.AddHours(10.68));
            if (Soir.LieuNonRegle) { return; }
            // Le Soleil du 14 octobre à 45° nord : au plus haut vers 12 h 34, déclinaison -8,4°
            double lat = 45 * Math.PI / 180, dec = -8.4 * Math.PI / 180;
            Decor.Forcer(Soir, "AltitudesSoleil", Enumerable.Range(0, 144).Select(i => {
                double angle = (i / 6.0 - 0.57) * 15 * Math.PI / 180;
                return Math.Asin(Math.Sin(lat) * Math.Sin(dec) + Math.Cos(lat) * Math.Cos(dec) * Math.Cos(angle)) * 180 / Math.PI;
            }).ToArray());
            // M31 passe au plus haut vers 0 h 05 cette nuit-là (ascension droite 10,7°, déclinaison 41,3°)
            Decor.Forcer(Soir, "HauteursCible", Seq.CibleChoisie == null ? null : SoireeVM.CourseDansLaNuit(10.7, 41.3, 10.7 / 15 - 12.08, 45));
            Decor.Forcer(Soir, "NuitTexte", T("Nuit noire de ") + (Langue.EnAnglais ? "19:43" : "19 h 43") + T(" à ") + (Langue.EnAnglais ? "05:27" : "5 h 27"));
            Decor.Forcer(Soir, "NuitEtatTexte", T("Il fait nuit noire — encore ") + "6 h 46" + (Langue.EnAnglais ? " min" : ""));
            if (crepuscule) {
                Decor.Forcer(Soir, "HeureTexte", "18:52"); Decor.Forcer(Soir, "Maintenant", midi.AddHours(6.87));
                Decor.Forcer(Soir, "NuitEtatTexte", T("Nuit noire dans ") + "51 min");
            }
            Decor.Forcer(Soir, "LuneIllumination", 0.22); Decor.Forcer(Soir, "LuneCroissante", true);
            Decor.Forcer(Soir, "LuneTexte", T("Lune éclairée à ") + "22 % (" + T("croissante") + ")" + T(" — ciel bien noir"));
            Decor.Forcer(Soir, "HeureFinTexte", Seq.PhotosFaites > 0 ? "22:56" : "23:16");
        }

        private void PhotoFenetre(string fichier, Action etat, int l, int h, bool nuit) {
            etat();
            crepuscule = fichier.Contains("-soir");
            Decor.Forcer(Soir, "VisionNuit", nuit);
            Decor.Forcer(Soir, "ambianceChoisie", Soir.Ambiances.First(a => a.Palette == (fichier.Contains("-atlasnoir") ? "PaletteAtlasNoir" : fichier.Contains("-atlas") ? "PaletteAtlas" : fichier.Contains("-galerie") ? "PaletteGalerie" : "PaletteSoiree")));
            Decor.Prevenir(Al); Decor.Prevenir(Seq);
            Decor.Appeler(Seq, "RafraichirTableauBord");
            Decor.Appeler(Soir, "Rafraichir");
            FigerHeure();
            var f = new SoireeFenetre(Soir) {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000,
                Width = l, Height = h, ShowActivated = false, ShowInTaskbar = false
            };
            f.Show();
            f.Width = l; f.Height = h;
            Decor.Mettre_A_Jour();
            Basculer();
            Decor.Patienter(0.35);          // la fin d'une éventuelle transition
            FigerHeure(); Decor.Prevenir(Soir);
            Decor.Mettre_A_Jour();
            if (fichier.Contains("reglages-alertes")) { ToutEnBas((DependencyObject)f.Content); Decor.Mettre_A_Jour(); }
            Enregistrer(fichier, (FrameworkElement)f.Content, f.Background);
            Restes(fichier, (FrameworkElement)f.Content);
            f.Hide(); f.DataContext = null; f.Content = null;
        }

        /// <summary>Fait défiler jusqu'en bas ce qui dépasse, pour photographier la fin d'un long volet.</summary>
        private static void ToutEnBas(DependencyObject d) {
            if (d is System.Windows.Controls.ScrollViewer s && s.IsVisible) { s.ScrollToEnd(); }
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++) { ToutEnBas(System.Windows.Media.VisualTreeHelper.GetChild(d, i)); }
        }

        private void PhotoPastille(string fichier, Action etat, bool nuit) {
            etat();
            Decor.Forcer(Soir, "ambianceChoisie", Soir.Ambiances[0]);
            Decor.Forcer(Soir, "VisionNuit", nuit);
            Decor.Appeler(Soir, "Rafraichir"); Decor.Prevenir(Soir);
            var p = new SoireePastille(Soir, () => { }) { Left = -20000, Top = -20000 };
            p.Show();
            Basculer(); Decor.Mettre_A_Jour(); Decor.Patienter(0.3); Decor.Mettre_A_Jour();
            Enregistrer(fichier, (FrameworkElement)p.Content, Decor.Brosse(60, 64, 72));
            Restes(fichier, (FrameworkElement)p.Content);
            p.Close();
        }

        private void PhotoPanneau(string fichier, Action etat, object cerveau, string gabarit, int largeur, string theme) {
            decor.ChoisirThemeNina(theme);
            etat();
            Decor.Appeler(Seq, "RafraichirTableauBord");
            Decor.Prevenir(Al); Decor.Prevenir(Seq);
            var contenu = new ContentPresenter { Content = cerveau, ContentTemplate = (DataTemplate)Application.Current.FindResource(gabarit) };
            var cadre = new Border { Child = contenu, Width = largeur, Background = (Brush)Application.Current.FindResource("BackgroundBrush") };
            // Une fenêtre très haute : on veut voir tout le panneau d'un coup
            var f = new Window { Content = cadre, WindowStyle = WindowStyle.None, SizeToContent = SizeToContent.WidthAndHeight, MaxHeight = 5000, Left = -20000, Top = -20000,
                ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual };
            f.Show();
            Basculer(); Decor.Mettre_A_Jour(); Decor.Patienter(0.25); Decor.Mettre_A_Jour();
            Enregistrer(fichier, cadre, null);
            Restes(fichier, cadre);
            f.Close();
        }

        // ---- --bascule : le clic sur « English », écran ouvert ----

        private void Basculer() { if (bascule) { Langue.Basculer(); } }

        /// <summary>Les textes restés dans l'ancienne langue, puis on la remet pour la vue suivante.</summary>
        private void Restes(string fichier, DependencyObject ecran) {
            if (!bascule) { return; }
            foreach (string texte in Textes(ecran).Distinct()) {
                string traduit = PhrasesGardees.Retraduire(texte);
                if (traduit != texte) { Console.WriteLine("RESTE " + fichier + " : " + texte.Replace("\n", " / ") + " → " + traduit.Replace("\n", " / ")); }
            }
            Langue.Basculer();
        }

        private static System.Collections.Generic.IEnumerable<string> Textes(DependencyObject element) {
            if (element is TextBlock t) { yield return t.Text; }
            if (element is FrameworkElement e && e.ToolTip is string bulle) { yield return bulle; }
            string nom = System.Windows.Automation.AutomationProperties.GetName(element);
            if (!string.IsNullOrEmpty(nom)) { yield return nom; }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++) {
                foreach (string dedans in Textes(VisualTreeHelper.GetChild(element, i))) { yield return dedans; }
            }
        }

        private void Enregistrer(string fichier, FrameworkElement element, Brush fond) {
            int l = (int)Math.Ceiling(element.ActualWidth), h = (int)Math.Ceiling(element.ActualHeight);
            var image = new RenderTargetBitmap((int)(l * echelle), (int)(h * echelle), 96 * echelle, 96 * echelle, PixelFormats.Pbgra32);
            if (fond != null) {
                var arriere = new DrawingVisual();
                using (var dc = arriere.RenderOpen()) { dc.DrawRectangle(fond, null, new Rect(0, 0, l, h)); }
                image.Render(arriere);
            }
            image.Render(element);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
            using (var flux = File.Create(Path.Combine(sortie, fichier + "-" + langue + ".png"))) { png.Save(flux); }
        }
    }
}
