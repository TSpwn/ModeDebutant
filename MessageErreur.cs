using System;

namespace ModeDebutant {

    /// <summary>
    /// Traduit une erreur pour l'utilisateur. Un seul cas particulier : N.I.N.A.
    /// a changé de version, et le plugin installé est resté celui d'avant. Il se
    /// charge quand même, puis échoue au premier bouton avec « Method not
    /// found… », incompréhensible. (Vérifié : c'est ce qui arrive à la DLL faite
    /// pour la 3.2 dans N.I.N.A. 3.3.)
    /// </summary>
    public static class MessageErreur {
        public static string Pour(Exception erreur) =>
            erreur is MissingMemberException || erreur is TypeLoadException
                ? Langue.T("cette édition du plugin n'est pas faite pour votre version de N.I.N.A. Mettez le plugin à jour (onglet Plugins), puis relancez N.I.N.A.")
                : erreur.Message;
    }
}
