using ModeDebutant.Soiree;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BancEcrans {

    /// <summary>
    /// Le chronomètre : combien coûte la fenêtre à l'ouverture, et surtout
    /// au repos — l'ordinateur est en train de photographier.
    /// </summary>
    internal static class Mesures {

        public static int Lancer(Decor decor) {
            var scenes = new Scenes(decor, null, "fr", null, false);
            Decor.Forcer(decor.Soiree, "animations", true);

            // Premier tour à vide : charge WPF et les bibliothèques
            var echauffement = Ouvrir(decor); Decor.Patienter(1.5); Detruire(echauffement);

            var durees = new List<double>();
            for (int i = 0; i < 5; i++) {
                var chrono = Stopwatch.StartNew();
                var f = Ouvrir(decor);
                Decor.Mettre_A_Jour();
                durees.Add(chrono.Elapsed.TotalMilliseconds);
                Decor.Patienter(0.3);
                Detruire(f);
            }
            Console.WriteLine("Ouverture de la fenêtre (médiane de 5) : " + durees.OrderBy(d => d).ElementAt(2).ToString("0") + " ms");

            // Ce que coûte un dessin complet de la fenêtre, avec et sans chaque morceau du décor
            scenes.Etape1();
            var g = Ouvrir(decor); Decor.Patienter(1);
            double Dessiner() {
                var toile = new System.Windows.Media.Imaging.RenderTargetBitmap(1186, 773, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                var c = Stopwatch.StartNew();
                for (int i = 0; i < 2; i++) { toile.Render((System.Windows.Media.Visual)g.Content); }
                return c.Elapsed.TotalMilliseconds / 2;
            }
            Dessiner();   // à vide
            Console.WriteLine("Un dessin complet : " + Dessiner().ToString("0") + " ms");
            foreach (var genre in new[] { typeof(ModeDebutant.CielVivant), typeof(ModeDebutant.SemisEtoiles) }) {
                foreach (var e in Descendants(g).Where(genre.IsInstanceOfType).Cast<UIElement>().ToList()) { e.Visibility = Visibility.Hidden; }
                Decor.Mettre_A_Jour();
                Console.WriteLine("  sans " + genre.Name + " : " + Dessiner().ToString("0") + " ms");
            }
            Detruire(g);

            if (Environment.GetEnvironmentVariable("BANC_DESSIN") == "1") { return 0; }

            foreach (var (nom, preparer) in new (string, Action)[] {
                ("étape 1, rien ne se passe", scenes.Etape1), ("pendant la série", scenes.SerieEnCours), ("étape 4, une cible choisie", scenes.Etape4Liste), ("étape 1, encore", scenes.Etape1) }) {
                preparer();
                var f = Ouvrir(decor);
                Decor.Patienter(3);
                var elements = Descendants(f).ToList();
                var processus = Process.GetCurrentProcess();
                var avant = processus.TotalProcessorTime;
                var chrono = Stopwatch.StartNew();
                Decor.Patienter(12);
                processus.Refresh();
                double cpu = (processus.TotalProcessorTime - avant).TotalMilliseconds / chrono.Elapsed.TotalMilliseconds * 100;
                Console.WriteLine(nom + " : " + elements.Count + " éléments visuels, " + cpu.ToString("0.00") + " % d'un cœur au repos (12 s), "
                    + elements.Count(e => e is UIElement u && u.HasAnimatedProperties) + " éléments animés en permanence");
                Detruire(f);
            }

            // Le coût d'un « tic » (chaque seconde, sur le fil d'interface)
            for (int i = 0; i < 50; i++) { Decor.Appeler(decor.Soiree, "Rafraichir"); }
            GC.Collect();
            long memoire = GC.GetAllocatedBytesForCurrentThread();
            var tic = Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++) { Decor.Appeler(decor.Soiree, "Rafraichir"); }
            Console.WriteLine("Un tic de l'écran : " + (tic.Elapsed.TotalMilliseconds).ToString("0") + " µs, "
                + ((GC.GetAllocatedBytesForCurrentThread() - memoire) / 1000 / 1024.0).ToString("0.0") + " ko alloués");
            return 0;
        }

        private static SoireeFenetre Ouvrir(Decor decor) {
            var f = new SoireeFenetre(decor.Soiree) {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000,
                Width = 1200, Height = 780, ShowActivated = false, ShowInTaskbar = false
            };
            f.Show();
            return f;
        }

        /// <summary>La croix ne fait que cacher la fenêtre : on coupe tout nous-mêmes.</summary>
        private static void Detruire(Window f) { f.Hide(); f.DataContext = null; f.Content = null; }

        public static IEnumerable<DependencyObject> Descendants(DependencyObject parent) {
            int n = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < n; i++) {
                var enfant = VisualTreeHelper.GetChild(parent, i);
                yield return enfant;
                foreach (var plusBas in Descendants(enfant)) { yield return plusBas; }
            }
        }
    }
}
