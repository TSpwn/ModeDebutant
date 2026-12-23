using System;

namespace ModeDebutant.AlignementPolaire {

    /// <summary>
    /// Ce que TPPA fait en ce moment, dit en clair. TPPA n'envoie que des
    /// phrases anglaises (« Solving image... », « Settling 1 s / 3 s ») : on les
    /// reconnaît à leur début. Une phrase inconnue passe telle quelle : mieux
    /// vaut de l'anglais qu'une étape cachée.
    /// </summary>
    public static class EtapesTppa {

        // L'ordre compte : la première ligne qui correspond gagne
        private static readonly (string Debut, Func<string> Texte)[] Etapes = {
            ("Plate solve failed", () => Langue.T("Ciel non reconnu : nouvel essai")),
            ("Plate solve unsuccessful", () => Langue.T("Ciel non reconnu : nouvel essai")),
            ("Image capture failed", () => Langue.T("Photo ratée : nouvel essai")),
            ("Capturing", () => Langue.T("Photo du ciel…")),
            ("Solving", () => Langue.T("Lecture des étoiles…")),
            ("Settling", () => Langue.T("On laisse la monture se stabiliser…")),
            ("Waiting for things to settle", () => Langue.T("On laisse la monture se stabiliser…")),
            ("Waiting for mount", () => Langue.T("On attend que la monture s'arrête…")),
            ("Waiting for dome", () => Langue.T("On attend la coupole…")),
            ("Slewing to initial position", () => Langue.T("La monture va au point de départ…")),
            ("Retrieving first measurement point", () => Langue.T("Point de mesure 1 sur 3…")),
            ("First measurement point", () => Langue.T("Point de mesure 1 sur 3…")),
            ("Retrieving second measurement point", () => Langue.T("Point de mesure 2 sur 3…")),
            ("Second measurement point", () => Langue.T("Point de mesure 2 sur 3…")),
            ("Retrieving final measurement point", () => Langue.T("Point de mesure 3 sur 3…")),
            ("Third measurement point", () => Langue.T("Point de mesure 3 sur 3…")),
            ("Calculating Error", () => Langue.T("Calcul de l'erreur…")),
        };

        public static string EnClair(string phrase) {
            if (string.IsNullOrWhiteSpace(phrase)) { return ""; }
            string nette = phrase.Trim();
            foreach (var (debut, texte) in Etapes) {
                if (nette.StartsWith(debut, StringComparison.OrdinalIgnoreCase)) { return texte(); }
            }
            return nette;
        }
    }
}
