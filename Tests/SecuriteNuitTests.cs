using ModeDebutant.Sequenceur;
using NINA.Core.Model;
using NINA.Sequencer.Conditions;
using NINA.Sequencer.Container;
using NINA.Sequencer.SequenceItem;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ModeDebutant.Tests {

    /// <summary>La nuit sans surveillance : s'arrêter quand il faut, attendre
    /// quand il faut, et surtout ne pas recommencer ce qui est fini.</summary>
    public class SecuriteNuitTests {

        /// <summary>Une fausse photo : elle se compte, c'est tout.</summary>
        private sealed class FaussePhoto : SequenceItem {
            public int Prises;
            public Action Apres;
            public override Task Execute(IProgress<ApplicationStatus> progress, CancellationToken token) {
                Prises++;
                Apres?.Invoke();
                return Task.CompletedTask;
            }
            public override object Clone() => new FaussePhoto();
        }

        /// <summary>« Tant que la cible est assez haute » : vrai un certain
        /// nombre de photos, puis faux.</summary>
        private sealed class TantQue : SequenceCondition {
            private readonly Func<bool> vrai;
            public TantQue(Func<bool> vrai) { this.vrai = vrai; }
            public override bool Check(ISequenceItem previousItem, ISequenceItem nextItem) => vrai();
            public override object Clone() => new TantQue(vrai);
        }

        private static (SequentialContainer cible, FaussePhoto photo) SerieDe(int photosDemandees) {
            var photo = new FaussePhoto();
            var boucle = new SequentialContainer();
            boucle.Add(photo);
            boucle.Add(new LoopCondition { Iterations = photosDemandees });
            var cible = new SequentialContainer();
            cible.Add(boucle);
            return (cible, photo);
        }

        private static Task Lancer(SequentialContainer cible) =>
            cible.Run(new Progress<ApplicationStatus>(), new CancellationTokenSource(TimeSpan.FromSeconds(20)).Token);

        [Fact]
        public async Task Pour_NINA_une_condition_seule_fait_recommencer_la_serie() {
            // Le défaut des versions jusqu'à 0.9.3, gardé ici comme rappel
            var (cible, photo) = SerieDe(5);
            cible.Add(new TantQue(() => photo.Prises < 12));
            await Lancer(cible);
            Assert.True(photo.Prises > 5, "prises : " + photo.Prises);
        }

        [Fact]
        public async Task Arret_trop_bas_la_serie_finie_ne_recommence_pas() {
            var (cible, photo) = SerieDe(5);
            PassageUnique.Ajouter(cible, new TantQue(() => photo.Prises < 12));
            await Lancer(cible);
            Assert.Equal(5, photo.Prises);
        }

        [Fact]
        public async Task Arret_trop_bas_la_serie_s_arrete_en_route() {
            var (cible, photo) = SerieDe(5);
            PassageUnique.Ajouter(cible, new TantQue(() => photo.Prises < 3));
            await Lancer(cible);
            Assert.Equal(3, photo.Prises);
        }

        [Fact]
        public void Etoiles_perdues_apres_trois_photos_vides_de_suite_une_seule_fois() {
            var veille = new VeilleEtoiles();
            foreach (int n in new[] { 100, 105, 98, 102, 101 }) { Assert.False(veille.Noter(n)); }
            Assert.False(veille.Noter(0));
            Assert.False(veille.Noter(4));
            Assert.True(veille.Noter(0));
            Assert.False(veille.Noter(0));
            Assert.False(veille.BaisseProgressive); // d'un coup : un nuage
        }

        [Fact]
        public void Etoiles_une_photo_ratee_isolee_ne_compte_pas() {
            var veille = new VeilleEtoiles();
            foreach (int n in new[] { 100, 100, 100, 0, 0, 100, 0, 0, 100 }) { Assert.False(veille.Noter(n)); }
            Assert.False(veille.Perdu);
        }

        [Fact]
        public void Etoiles_un_voile_ou_une_cible_qui_baisse_ne_suffit_pas() {
            var veille = new VeilleEtoiles();
            foreach (int n in new[] { 100, 100, 100, 60, 50, 45, 40, 38, 36 }) { Assert.False(veille.Noter(n)); }
        }

        [Fact]
        public void Etoiles_jamais_vues_on_ne_dit_pas_qu_elles_ont_disparu() {
            var veille = new VeilleEtoiles();
            for (int i = 0; i < 10; i++) { Assert.False(veille.Noter(0)); }
            // Champ très pauvre : 3 ou 4 étoiles, le hasard fait tout
            veille = new VeilleEtoiles();
            foreach (int n in new[] { 4, 3, 4, 0, 0, 0, 0 }) { Assert.False(veille.Noter(n)); }
        }

        [Fact]
        public void Etoiles_baisse_lente_puis_plus_rien_on_pense_a_la_buee() {
            var veille = new VeilleEtoiles();
            foreach (int n in new[] { 100, 100, 100, 100, 100, 80, 65, 50, 40, 30 }) { veille.Noter(n); }
            veille.Noter(10); veille.Noter(5);
            Assert.True(veille.Noter(0));
            Assert.True(veille.BaisseProgressive);
        }

        [Fact]
        public void Etoiles_apres_une_pause_interrompue_une_photo_vide_suffit() {
            var veille = new VeilleEtoiles();
            foreach (int n in new[] { 100, 100, 100, 0, 0, 0 }) { veille.Noter(n); }
            veille.Repartir(cielRevenu: false);
            Assert.True(veille.Noter(0));
            veille.Repartir(cielRevenu: true);
            Assert.False(veille.Noter(0));
        }

        [Fact]
        public void Etoiles_la_cible_baissait_deja_on_repart_comme_avant_le_nuage() {
            // La cible descend, un voile s'installe : 40 étoiles suffisaient à la
            // série juste avant le nuage. Il n'en faut pas 50 pour repartir.
            var veille = new VeilleEtoiles();
            foreach (int n in new[] { 100, 100, 100, 100, 100, 60, 50, 45, 42, 40, 40, 40, 0, 0, 0 }) { veille.Noter(n); }
            Assert.True(veille.Perdu);
            Assert.True(veille.CielRevenu(40));
            Assert.False(veille.CielRevenu(24)); // encore presque vide
        }

        [Fact]
        public void Etoiles_un_ciel_a_moitie_revenu_ne_suffit_pas() {
            var veille = CielPerdu();
            Assert.False(veille.CielRevenu(30));
            Assert.True(veille.CielRevenu(55));
        }

        [Fact]
        public async Task Etoiles_deux_fils_a_la_fois_ne_se_marchent_pas_dessus() {
            // Les photos sont notées sur un fil, la pause interroge depuis un autre
            var veille = new VeilleEtoiles();
            using var fin = new CancellationTokenSource();
            var lecture = Task.Run(() => { while (!fin.IsCancellationRequested) { veille.CielRevenu(50); } });
            try {
                for (int i = 0; i < 1000 && !lecture.IsFaulted; i++) { veille.Noter(100 + i % 7); }
            } finally { fin.Cancel(); }
            await lecture;
        }

        // ---- L'attente, avec une horloge qui avance toute seule ----

        private static VeilleEtoiles CielPerdu() {
            var veille = new VeilleEtoiles();
            foreach (int n in new[] { 100, 100, 100, 0, 0, 0 }) { veille.Noter(n); }
            return veille;
        }

        private static async Task<(FinDAttente fin, int essais, TimeSpan duree)> Attendre(
            Func<int, int?> etoilesAuNiemeEssai, Func<TimeSpan, bool> sortir = null) {
            var horloge = TimeSpan.Zero;
            int essais = 0;
            var fin = await AttenteDuCiel.Attendre(CielPerdu(), TimeSpan.FromMinutes(2),
                () => TimeSpan.FromMinutes(60) - horloge,
                j => { essais++; horloge += TimeSpan.FromSeconds(30); return Task.FromResult(etoilesAuNiemeEssai(essais)); },
                () => sortir != null && sortir(horloge),
                CancellationToken.None,
                (d, j) => { horloge += d; return Task.CompletedTask; });
            return (fin, essais, horloge);
        }

        [Fact]
        public async Task Attente_le_ciel_revient_au_troisieme_essai() {
            var r = await Attendre(n => n < 3 ? 10 : 80);
            Assert.Equal(FinDAttente.CielRevenu, r.fin);
            Assert.Equal(3, r.essais);
        }

        [Fact]
        public async Task Attente_ciel_bouche_toute_la_nuit_on_s_arrete_a_la_limite() {
            var r = await Attendre(n => 0);
            Assert.Equal(FinDAttente.TropLong, r.fin);
            Assert.InRange(r.duree.TotalMinutes, 60, 63);
        }

        [Fact]
        public async Task Attente_photo_d_essai_en_echec_on_continue_d_attendre() {
            var r = await Attendre(n => n < 4 ? (int?)null : 100);
            Assert.Equal(FinDAttente.CielRevenu, r.fin);
            Assert.Equal(4, r.essais);
        }

        [Fact]
        public async Task Attente_on_rend_la_main_pour_le_retournement_au_meridien() {
            var r = await Attendre(n => 0, t => t >= TimeSpan.FromMinutes(10));
            Assert.Equal(FinDAttente.Interrompue, r.fin);
            Assert.InRange(r.duree.TotalMinutes, 10, 11);
        }

        [Fact]
        public async Task Attente_bouton_arreter_on_sort_tout_de_suite() {
            using var arret = new CancellationTokenSource();
            arret.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AttenteDuCiel.Attendre(
                CielPerdu(), TimeSpan.FromMinutes(2), () => TimeSpan.FromMinutes(60),
                j => Task.FromResult<int?>(0), () => false, arret.Token, (d, j) => Task.CompletedTask));
        }
    }
}
