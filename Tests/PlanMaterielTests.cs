using ModeDebutant.Sequenceur;
using System;
using System.Collections.Generic;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>Ce que le matériel ajoute à la nuit, et ce qu'on fait quand
    /// ça rate : les décisions seules, sans N.I.N.A.</summary>
    public class PlanMaterielTests {

        // ---- Quoi ajouter, et dans quel ordre ----

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]   // interrupteur laissé allumé, moteur débranché
        [InlineData(true, false)]   // moteur branché, mais rien demandé
        public void Sans_mise_au_point_ni_guidage_rien_ne_change(bool moteur, bool voulue) {
            foreach (var guideur in new[] { TypeGuideur.Aucun, TypeGuideur.DitherSeul }) {
                foreach (bool roue in new[] { false, true }) {
                    var plan = PlanMateriel.Etablir(new SituationMateriel {
                        FocuserConnecte = moteur, MiseAuPointVoulue = voulue, RoueConnectee = roue, FiltreChoisi = roue, Guideur = guideur
                    });
                    Assert.True(plan.EstVide);
                    Assert.Empty(plan.AvantLesPhotos);
                    Assert.Empty(plan.PendantLesPhotos);
                    Assert.False(plan.AvecMiseAuPoint);
                    Assert.False(plan.AvecGuidage);
                }
            }
        }

        [Fact]
        public void Aucune_information_rien_ne_change() {
            Assert.True(PlanMateriel.Etablir(null).EstVide);
        }

        [Fact]
        public void Tout_le_materiel_filtre_puis_nettete_puis_guidage() {
            var plan = PlanMateriel.Etablir(new SituationMateriel {
                FocuserConnecte = true, MiseAuPointVoulue = true, RoueConnectee = true, FiltreChoisi = true, Guideur = TypeGuideur.Vrai
            });
            Assert.Equal(new[] { EtapeMateriel.PoserFiltre, EtapeMateriel.MiseAuPoint, EtapeMateriel.DemarrerGuidage }, plan.AvantLesPhotos);
            Assert.Equal(new[] { VeilleMateriel.MiseAuPointTemps, VeilleMateriel.MiseAuPointTemperature, VeilleMateriel.MiseAuPointNettete,
                VeilleMateriel.MiseAuPointFiltre, VeilleMateriel.ReprendreGuidage }, plan.PendantLesPhotos);
            Assert.True(plan.ArreterGuidageALaFin);
        }

        [Fact]
        public void Sans_roue_a_filtres_on_ne_parle_pas_de_filtre() {
            var plan = PlanMateriel.Etablir(new SituationMateriel { FocuserConnecte = true, MiseAuPointVoulue = true, FiltreChoisi = true });
            Assert.Equal(new[] { EtapeMateriel.MiseAuPoint }, plan.AvantLesPhotos);
            Assert.DoesNotContain(VeilleMateriel.MiseAuPointFiltre, plan.PendantLesPhotos);
            Assert.False(plan.AvecGuidage);
        }

        [Fact]
        public void Guidage_seul_pas_de_mise_au_point() {
            var plan = PlanMateriel.Etablir(new SituationMateriel { FocuserConnecte = true, Guideur = TypeGuideur.Vrai });
            Assert.Equal(new[] { EtapeMateriel.DemarrerGuidage }, plan.AvantLesPhotos);
            Assert.Equal(new[] { VeilleMateriel.ReprendreGuidage }, plan.PendantLesPhotos);
        }

        [Theory]
        [InlineData(false, null, TypeGuideur.Aucun)]
        [InlineData(false, "Direct_Guider", TypeGuideur.Aucun)]
        [InlineData(true, "Direct_Guider", TypeGuideur.DitherSeul)]
        [InlineData(true, "PHD2_Single", TypeGuideur.Vrai)]
        [InlineData(true, null, TypeGuideur.Vrai)]
        public void Le_direct_guider_ne_guide_pas(bool connecte, string identifiant, TypeGuideur attendu) {
            Assert.Equal(attendu, PlanMateriel.ReconnaitreGuideur(connecte, identifiant));
        }

        // ---- Ne pas s'acharner ----

        private static readonly DateTime Minuit = new DateTime(2026, 12, 22, 0, 0, 0);
        private static DateTime A(int minutes) => Minuit.AddMinutes(minutes);

        [Fact]
        public void Mise_au_point_ratee_repos_puis_un_seul_nouvel_essai_puis_abandon() {
            var garde = new GardeFou(1, TimeSpan.FromMinutes(30), 3);
            Assert.Equal(DecisionGarde.Pause, garde.Echec(A(0)));
            Assert.False(garde.PauseFinie(A(29)));
            Assert.True(garde.PauseFinie(A(30)));
            Assert.False(garde.PauseFinie(A(31)));   // « oui » une seule fois
            Assert.Equal(DecisionGarde.Pause, garde.Echec(A(31)));
            Assert.True(garde.PauseFinie(A(61)));
            Assert.Equal(DecisionGarde.Abandon, garde.Echec(A(62)));
            Assert.True(garde.Abandonne);
            Assert.False(garde.PauseFinie(A(600)));
            garde.Pardonner();
            Assert.True(garde.Abandonne);            // le retour du ciel n'y change rien
        }

        [Fact]
        public void Une_reussite_remet_le_compte_a_zero() {
            var garde = new GardeFou(1, TimeSpan.FromMinutes(30), 3);
            garde.Echec(A(0)); garde.Echec(A(30));
            garde.Reussite();
            Assert.Equal(DecisionGarde.Pause, garde.Echec(A(60)));
            Assert.False(garde.Abandonne);
        }

        [Fact]
        public void Guidage_trois_essais_puis_pause_mais_jamais_d_abandon() {
            var garde = new GardeFou(3, TimeSpan.FromMinutes(10), 0);
            Assert.Equal(DecisionGarde.Continuer, garde.Echec(A(0)));
            Assert.Equal(DecisionGarde.Continuer, garde.Echec(A(2)));
            Assert.Equal(DecisionGarde.Pause, garde.Echec(A(4)));
            for (int i = 1; i < 30; i++) {
                Assert.True(garde.PauseFinie(A(4 + i * 10)));
                Assert.Equal(DecisionGarde.Pause, garde.Echec(A(4 + i * 10)));   // un seul essai, puis repos
            }
            Assert.False(garde.Abandonne);
        }

        [Fact]
        public void Les_etoiles_reviennent_on_n_attend_pas_la_fin_du_repos() {
            var garde = new GardeFou(3, TimeSpan.FromMinutes(10), 0);
            garde.Echec(A(0)); garde.Echec(A(1)); garde.Echec(A(2));
            garde.Pardonner();
            Assert.False(garde.EnPause);
            Assert.Equal(DecisionGarde.Continuer, garde.Echec(A(3)));
        }

        // ---- Les flats ----

        private static List<Escale> Parcours(bool flats, bool darks, bool reporter) {
            var vues = new List<Escale>();
            bool flatsRegles = false, darksRegles = false, reportes = false;
            while (vues.Count < 10) {
                var escale = PlanFlats.EscaleSuivante(flats, flatsRegles, reportes, darks, darksRegles);
                vues.Add(escale);
                if (escale == Escale.Fin) { break; }
                if (escale == Escale.Darks) { darksRegles = true; }
                else if (reporter && !reportes) { reportes = true; }
                else { flatsRegles = true; }
            }
            return vues;
        }

        [Fact]
        public void Ordre_des_escales() {
            Assert.Equal(new[] { Escale.Fin }, Parcours(false, false, false));
            Assert.Equal(new[] { Escale.Darks, Escale.Fin }, Parcours(false, true, false));  // comme avant
            Assert.Equal(new[] { Escale.Flats, Escale.Fin }, Parcours(true, false, false));
            Assert.Equal(new[] { Escale.Flats, Escale.Darks, Escale.Fin }, Parcours(true, true, false));
            Assert.Equal(new[] { Escale.Flats, Escale.Darks, Escale.Flats, Escale.Fin }, Parcours(true, true, true));
        }

        [Theory]
        [InlineData(10.0, SouciFlat.TropSombre)]
        [InlineData(9.5, SouciFlat.TropSombre)]
        [InlineData(0.01, SouciFlat.TropClair)]
        [InlineData(0.012, SouciFlat.TropClair)]
        [InlineData(1.3, SouciFlat.LumiereInstable)]
        public void Le_dernier_essai_dit_ce_qui_ne_va_pas(double pose, SouciFlat attendu) {
            Assert.Equal(attendu, PlanFlats.Diagnostiquer(pose));
        }

        [Fact]
        public void Flat_brule_seulement_si_beaucoup_de_pixels_sont_pleins() {
            const long image = 20_000_000;
            Assert.False(PlanFlats.EstSature(65535, 3000, 16, image));      // pixels chauds
            Assert.False(PlanFlats.EstSature(40000, 5_000_000, 16, image)); // beaucoup d'égaux, mais loin du plafond
            Assert.True(PlanFlats.EstSature(65535, 1_000_000, 16, image));
            Assert.True(PlanFlats.EstSature(65532, 1_000_000, 16, image));  // caméra 14 bits étalée sur 16
            Assert.False(PlanFlats.EstSature(0, 0, 0, 0));                  // statistiques absentes
        }

        [Fact]
        public void Luminosite_du_panneau_au_milieu_de_sa_plage() {
            Assert.Equal(128, PlanFlats.LuminositePanneau(1, 255));
            Assert.Equal(50, PlanFlats.LuminositePanneau(0, 100));
            Assert.Equal(1, PlanFlats.LuminositePanneau(1, 1));
            Assert.Equal(0, PlanFlats.LuminositePanneau(0, 0));
        }

        // ---- La traduction ----

        [Fact]
        public void Le_dictionnaire_anglais_se_charge_avec_les_textes_du_materiel() {
            // (Un mot en double dans un dictionnaire empêcherait tout le plugin de démarrer.)
            Assert.Equal("Number of flats", Anglais.Mots["Nombre de flats"]);
        }
    }
}
