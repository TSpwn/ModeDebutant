using System;
using System.Collections.Concurrent;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModeDebutant.Sequenceur {

    /// <summary>
    /// Un petit dessin de la cible : une galaxie, une nébuleuse, un amas…
    ///
    /// Ce n'est PAS une photo de l'objet, seulement une idée de son genre,
    /// calculée ici, sans Internet. Les étoiles et l'inclinaison sont tirées au
    /// hasard d'après le nom : le même objet a toujours le même dessin.
    /// </summary>
    public static class ApercuCible {

        public enum Genre { Etoiles, Galaxie, Nebuleuse, Planetaire, Amas, Globulaire }

        private const int Largeur = 540, Hauteur = 360;
        private static readonly ConcurrentDictionary<string, BitmapSource> Faits = new ConcurrentDictionary<string, BitmapSource>();

        /// <summary>Le genre, d'après le code du catalogue de N.I.N.A. (« GALXY », « OPNCL »…).</summary>
        public static Genre Lire(string code) {
            switch ((code ?? "").ToUpperInvariant()) {
                case "GALXY": case "GALCL": case "GX+DN": return Genre.Galaxie;
                case "BRTNB": case "DRKNB": case "SNREM": case "CL+NB": case "LMCCN": case "SMCCN": case "LMCDN": case "SMCDN": return Genre.Nebuleuse;
                case "PLNNB": return Genre.Planetaire;
                case "OPNCL": case "LMCOC": case "SMCOC": case "ASTER": return Genre.Amas;
                case "GLOCL": case "LMCGC": case "SMCGC": return Genre.Globulaire;
                default: return Genre.Etoiles;
            }
        }

        /// <summary>Le dessin, figé : on peut le demander depuis n'importe quel fil.</summary>
        public static BitmapSource Pour(string nom, Genre genre) => Faits.GetOrAdd(genre + "|" + nom, _ => Dessiner(Graine(nom), genre));

        // string.GetHashCode change à chaque lancement : on compte soi-même
        private static int Graine(string nom) {
            int graine = 17;
            foreach (char c in nom ?? "") { graine = unchecked(graine * 31 + c); }
            return graine & 0x7FFFFFFF;
        }

        private static BitmapSource Dessiner(int graine, Genre genre) {
            var sort = new Random(graine);
            var toile = new float[Largeur * Hauteur * 3];
            var bruit = new Bruit(sort);

            double angle = -0.25 - sort.NextDouble() * 0.6, aplati = 0.32 + sort.NextDouble() * 0.3;
            double cos = Math.Cos(angle), sin = Math.Sin(angle), sens = sort.Next(2) * 2 - 1;
            for (int y = 0; y < Hauteur; y++) {
                for (int x = 0; x < Largeur; x++) {
                    double dx = (x - Largeur / 2.0) / (Hauteur / 2.0), dy = (y - Hauteur / 2.0) / (Hauteur / 2.0);
                    double r = 0, v = 0, b = 0;
                    if (genre == Genre.Galaxie) {
                        double u = dx * cos + dy * sin, w = (-dx * sin + dy * cos) / aplati, d = Math.Sqrt(u * u + w * w);
                        double bras = 0.5 + 0.5 * Math.Cos(2 * Math.Atan2(w, u) + sens * 5.2 * Math.Log(d + 0.12));
                        double disque = Math.Exp(-d * 2.1) * (0.30 + 0.70 * bras * bras) * (0.65 + 0.7 * bruit.Lire(u * 7, w * 7));
                        double coeur = Math.Exp(-d * d * 26) * 0.95 + Math.Exp(-d * 6) * 0.35;
                        r = disque * 0.62 + coeur * 1.00; v = disque * 0.74 + coeur * 0.90; b = disque * 1.08 + coeur * 0.72;
                    } else if (genre == Genre.Nebuleuse) {
                        double d = Math.Sqrt(dx * dx * 0.55 + dy * dy);
                        double voile = bruit.Lire(dx * 2.2 + 5, dy * 2.2) * 0.7 + bruit.Lire(dx * 6, dy * 6 + 9) * 0.3;
                        double gaz = Math.Max(0, voile * 1.75 - 0.42) * Math.Exp(-d * d * 1.7), creux = bruit.Lire(dx * 3.4 + 20, dy * 3.4);
                        r = gaz * 1.10; v = gaz * (0.22 + 0.28 * creux); b = gaz * (0.42 + 0.45 * creux);
                    } else if (genre == Genre.Planetaire) {
                        double d = Math.Sqrt(dx * dx + dy * dy * 1.25), anneau = Math.Exp(-Math.Pow((d - 0.30) / 0.085, 2)), dedans = Math.Exp(-Math.Pow(d / 0.24, 4));
                        double grain = 0.75 + 0.5 * bruit.Lire(dx * 8, dy * 8);
                        r = anneau * 0.95 * grain; v = (anneau * 0.45 + dedans * 0.42) * grain; b = (anneau * 0.40 + dedans * 0.60) * grain;
                    } else if (genre == Genre.Globulaire) {
                        double d = Math.Sqrt(dx * dx + dy * dy), halo = Math.Exp(-d * 5.5) * 0.75;
                        r = halo; v = halo * 0.88; b = halo * 0.68;
                    } else if (genre == Genre.Amas) {
                        double halo = Math.Exp(-(dx * dx * 0.8 + dy * dy) * 3.2) * 0.30 * (0.5 + bruit.Lire(dx * 3, dy * 3));
                        r = halo * 0.45; v = halo * 0.70; b = halo * 1.25;
                    }
                    int i = (y * Largeur + x) * 3;
                    // Un ciel bleu nuit, jamais noir
                    toile[i] = (float)(0.055 + r); toile[i + 1] = (float)(0.085 + v); toile[i + 2] = (float)(0.215 + b);
                }
            }

            // Les étoiles du fond, puis celles de l'amas
            for (int i = 0; i < 170; i++) { Etoile(toile, sort.NextDouble() * Largeur, sort.NextDouble() * Hauteur, 0.6 + Math.Pow(sort.NextDouble(), 7) * 2.4, sort); }
            int serrees = genre == Genre.Globulaire ? 420 : genre == Genre.Amas ? 26 : 0;
            for (int i = 0; i < serrees; i++) {
                double a = sort.NextDouble() * Math.PI * 2, d = Math.Pow(sort.NextDouble(), genre == Genre.Globulaire ? 1.9 : 0.8) * Hauteur * (genre == Genre.Globulaire ? 0.42 : 0.33);
                Etoile(toile, Largeur / 2.0 + Math.Cos(a) * d, Hauteur / 2.0 + Math.Sin(a) * d, genre == Genre.Globulaire ? 0.6 + sort.NextDouble() * 0.7 : 1.3 + Math.Pow(sort.NextDouble(), 2) * 2.6, sort);
            }

            var pixels = new byte[Largeur * Hauteur * 4];
            for (int i = 0, j = 0; i < toile.Length; i += 3, j += 4) {
                pixels[j] = Octet(toile[i + 2]); pixels[j + 1] = Octet(toile[i + 1]); pixels[j + 2] = Octet(toile[i]); pixels[j + 3] = 255;
            }
            var image = BitmapSource.Create(Largeur, Hauteur, 96, 96, PixelFormats.Bgr32, null, pixels, Largeur * 4);
            image.Freeze();
            return image;
        }

        // Les parties très lumineuses s'arrondissent vers le blanc au lieu de couper net
        private static byte Octet(float v) => (byte)(255 * (v < 0.7f ? v : 0.7 + 0.3 * (1 - Math.Exp(-(v - 0.7) / 0.3))));

        private static void Etoile(float[] toile, double cx, double cy, double rayon, Random sort) {
            double chaud = sort.NextDouble();   // du bleuté au doré
            double r = 0.82 + 0.18 * chaud, v = 0.90, b = 1.0 - 0.30 * chaud, force = 0.55 + 0.45 * sort.NextDouble();
            int bord = (int)Math.Ceiling(rayon * 3);
            for (int y = Math.Max(0, (int)cy - bord); y <= Math.Min(Hauteur - 1, (int)cy + bord); y++) {
                for (int x = Math.Max(0, (int)cx - bord); x <= Math.Min(Largeur - 1, (int)cx + bord); x++) {
                    double e = force * Math.Exp(-((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (rayon * rayon * 0.9));
                    int i = (y * Largeur + x) * 3;
                    toile[i] += (float)(e * r); toile[i + 1] += (float)(e * v); toile[i + 2] += (float)(e * b);
                }
            }
        }

        /// <summary>Un hasard doux, en nuages : quatre grilles de plus en plus fines, additionnées.</summary>
        private sealed class Bruit {
            private readonly double[] cases = new double[256];
            public Bruit(Random sort) { for (int i = 0; i < 256; i++) { cases[i] = sort.NextDouble(); } }

            public double Lire(double x, double y) {
                double total = 0, poids = 0.5;
                for (int n = 0; n < 4; n++) { total += Une(x, y) * poids; x *= 2.03; y *= 2.03; poids /= 2; }
                return total / 0.9375;
            }

            private double Une(double x, double y) {
                int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
                double fx = x - x0, fy = y - y0;
                fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                return (Case(x0, y0) * (1 - fx) + Case(x0 + 1, y0) * fx) * (1 - fy) + (Case(x0, y0 + 1) * (1 - fx) + Case(x0 + 1, y0 + 1) * fx) * fy;
            }

            private double Case(int x, int y) => cases[(x * 73 + y * 179 + ((x * y) & 31) * 7) & 255];
        }
    }
}
