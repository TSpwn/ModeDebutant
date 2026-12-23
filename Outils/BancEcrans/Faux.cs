using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace BancEcrans {

    /// <summary>
    /// Un figurant : il se fait passer pour n'importe quelle interface de
    /// N.I.N.A. (caméra, monture, guidage…) et répond poliment « rien » à
    /// tout, sauf aux questions dont on lui a soufflé la réponse.
    ///
    /// DispatchProxy fabrique la classe à la volée : pas besoin d'écrire les
    /// dizaines de méthodes de chaque interface.
    /// </summary>
    public class Faux : DispatchProxy {

        /// <summary>Réponses connues d'avance, par type (CameraInfo, TelescopeInfo…).</summary>
        public static readonly Dictionary<Type, object> Reponses = new Dictionary<Type, object>();

        private readonly Dictionary<string, object> proprietes = new Dictionary<string, object>();

        public static T Creer<T>() where T : class => (T)Creer(typeof(T));

        public static object Creer(Type interfaceVoulue) {
            var fabrique = typeof(DispatchProxy).GetMethods()
                .First(m => m.Name == "Create" && m.GetGenericArguments().Length == 2)
                .MakeGenericMethod(interfaceVoulue, typeof(Faux));
            return fabrique.Invoke(null, null);
        }

        protected override object Invoke(MethodInfo methode, object[] arguments) {
            string nom = methode.Name;
            if (nom.StartsWith("set_")) { proprietes[nom.Substring(4)] = arguments[0]; return null; }
            if (nom.StartsWith("get_") && proprietes.TryGetValue(nom.Substring(4), out var valeur)) { return valeur; }
            if (nom.StartsWith("add_") || nom.StartsWith("remove_")) { return null; }
            return ParDefaut(methode.ReturnType);
        }

        private static object ParDefaut(Type type) {
            if (type == typeof(void)) { return null; }
            if (Reponses.TryGetValue(type, out var connue)) { return connue; }
            if (type == typeof(Task)) { return Task.CompletedTask; }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>)) {
                var contenu = type.GetGenericArguments()[0];
                return typeof(Task).GetMethod(nameof(Task.FromResult)).MakeGenericMethod(contenu).Invoke(null, new[] { ParDefaut(contenu) });
            }
            if (type == typeof(string)) { return ""; }
            if (type.IsValueType) { return Activator.CreateInstance(type); }
            if (type.IsArray) { return Array.CreateInstance(type.GetElementType(), 0); }
            if (type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type) && type.IsInterface) {
                return Array.CreateInstance(type.GetGenericArguments()[0], 0);
            }
            if (type.IsInterface) { return null; }
            if (type.GetConstructor(Type.EmptyTypes) != null && type.Name.EndsWith("Info")) {
                return Reponses[type] = Activator.CreateInstance(type);
            }
            return null;
        }
    }
}
