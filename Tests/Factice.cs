using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Un faux service de N.I.N.A. (caméra, monture, profil…), fabriqué à la
    /// volée. N.I.N.A. a des dizaines d'interfaces, et elles ne sont pas tout
    /// à fait les mêmes en 3.2 et en 3.3 : plutôt que d'écrire chaque faux
    /// appareil à la main, celui-ci répond à tout par une valeur neutre
    /// (0, faux, texte vide, ou un autre faux service).
    ///
    /// Il note les ordres reçus (Appels), et on peut lui dicter une réponse
    /// (Repondre).
    /// </summary>
    public class Factice : DispatchProxy {

        private readonly Dictionary<string, Func<object[], object>> reponses = new Dictionary<string, Func<object[], object>>();
        private readonly Dictionary<string, object> memoire = new Dictionary<string, object>();

        /// <summary>Les méthodes appelées, dans l'ordre (sans les lectures de propriétés).</summary>
        public List<string> Appels { get; } = new List<string>();

        public static T Creer<T>() where T : class => DispatchProxy.Create<T, Factice>();

        /// <summary>L'envers du décor d'un faux service.</summary>
        public static Factice De(object service) => (Factice)service;

        public Factice Repondre(string methode, Func<object[], object> reponse) {
            reponses[methode] = reponse;
            return this;
        }

        protected override object Invoke(MethodInfo methode, object[] arguments) {
            string nom = methode.Name;
            if (!methode.IsSpecialName) { lock (Appels) { Appels.Add(nom); } }
            if (reponses.TryGetValue(nom, out var reponse)) { return reponse(arguments); }

            if (nom.StartsWith("set_")) { memoire["get_" + nom.Substring(4)] = arguments.Last(); return null; }
            lock (memoire) {
                // Même question, même réponse : un faux profil reste le même profil
                if (!memoire.TryGetValue(nom, out var valeur)) {
                    valeur = Neutre(methode.ReturnType);
                    if (nom.StartsWith("get_")) { memoire[nom] = valeur; }
                }
                return valeur;
            }
        }

        private static object Neutre(Type type) {
            if (type == typeof(void)) { return null; }
            if (type == typeof(string)) { return ""; }
            if (type == typeof(Task)) { return Task.CompletedTask; }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>)) {
                var resultat = type.GetGenericArguments()[0];
                return typeof(Task).GetMethod(nameof(Task.FromResult)).MakeGenericMethod(resultat)
                    .Invoke(null, new[] { Neutre(resultat) });
            }
            if (type.IsValueType) { return Activator.CreateInstance(type); }
            if (type.IsArray) { return Array.CreateInstance(type.GetElementType(), 0); }
            if (type.IsInterface) {
                if (type.IsGenericType && type.GetGenericArguments().Length == 1) {
                    var liste = typeof(List<>).MakeGenericType(type.GetGenericArguments());
                    if (type.IsAssignableFrom(liste)) { return Activator.CreateInstance(liste); }
                }
                return typeof(DispatchProxy).GetMethod(nameof(DispatchProxy.Create), 2, Type.EmptyTypes)
                    .MakeGenericMethod(type, typeof(Factice)).Invoke(null, null);
            }
            return type.IsAbstract || type.GetConstructor(Type.EmptyTypes) == null ? null : Activator.CreateInstance(type);
        }
    }
}
