using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace ModeDebutant.Tests {

    /// <summary>
    /// La doublure : elle tient la place d'un morceau de N.I.N.A. (caméra,
    /// guidage, historique…) pour essayer les VRAIES instructions de N.I.N.A.
    /// sans aucun matériel. Elle note les ordres reçus dans l'ordre, répond ce
    /// que le test lui dit de répondre, et « rien de spécial » pour le reste.
    /// </summary>
    public class Doublure : DispatchProxy {

        private readonly Dictionary<string, Func<object[], object>> reponses = new Dictionary<string, Func<object[], object>>();
        private readonly Dictionary<string, object> memoire = new Dictionary<string, object>();

        public static T De<T>(params (string methode, Func<object[], object> reponse)[] reponses) where T : class {
            object doublure = DispatchProxy.Create<T, Doublure>();
            foreach (var (methode, reponse) in reponses) { ((Doublure)doublure).reponses[methode] = reponse; }
            return (T)doublure;
        }

        protected override object Invoke(MethodInfo methode, object[] arguments) {
            // Les paramètres « out » doivent toujours contenir quelque chose
            var parametres = methode.GetParameters();
            for (int i = 0; i < parametres.Length; i++) {
                var type = parametres[i].ParameterType;
                if (type.IsByRef && arguments[i] == null && type.GetElementType().IsValueType) {
                    arguments[i] = Activator.CreateInstance(type.GetElementType());
                }
            }
            if (reponses.TryGetValue(methode.Name, out var reponse)) { return reponse(arguments); }
            if (methode.Name.StartsWith("set_")) { memoire[methode.Name.Substring(4)] = arguments[0]; return null; }
            string cle = methode.Name.StartsWith("get_") ? methode.Name.Substring(4) : methode.Name;
            if (!memoire.TryGetValue(cle, out object valeur)) { memoire[cle] = valeur = ParDefaut(methode.ReturnType); }
            return valeur;
        }

        private static object ParDefaut(Type type) {
            if (type == typeof(void)) { return null; }
            if (type == typeof(string)) { return ""; }
            if (type == typeof(Task)) { return Task.CompletedTask; }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>)) {
                var resultat = type.GetGenericArguments()[0];
                return typeof(Task).GetMethod(nameof(Task.FromResult)).MakeGenericMethod(resultat)
                    .Invoke(null, new[] { ParDefaut(resultat) });
            }
            if (type.IsValueType) { return Activator.CreateInstance(type); }
            if (type.IsInterface) {
                return typeof(DispatchProxy).GetMethods().First(m => m.Name == "Create" && m.GetGenericArguments().Length == 2)
                    .MakeGenericMethod(type, typeof(Doublure)).Invoke(null, null);
            }
            return !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null ? Activator.CreateInstance(type) : null;
        }
    }
}
