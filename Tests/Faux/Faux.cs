using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Un faux morceau de N.I.N.A., fabriqué à la demande pour n'importe
    /// quelle interface : <c>Faux.De&lt;ICameraMediator&gt;()</c>.
    /// Par défaut il ne fait rien et répond « vide » (0, faux, tâche déjà
    /// finie). On lui apprend des réponses avec <see cref="Repondre"/>, on
    /// relit ce qu'on lui a demandé avec <see cref="Appels"/>, et on déclenche
    /// ses événements avec <see cref="Declencher"/>.
    /// </summary>
    public class Faux : DispatchProxy {

        public sealed class Appel {
            public string Nom;
            public object[] Arguments;
            public override string ToString() => Nom + "(" + string.Join(", ", Arguments) + ")";
        }

        private readonly ConcurrentQueue<Appel> journal = new ConcurrentQueue<Appel>();
        private readonly ConcurrentDictionary<string, Func<object[], object>> reponses = new ConcurrentDictionary<string, Func<object[], object>>();
        private readonly ConcurrentDictionary<string, object> proprietes = new ConcurrentDictionary<string, object>();
        private readonly Dictionary<string, Delegate> abonnes = new Dictionary<string, Delegate>();

        public static T De<T>() where T : class => Create<T, Faux>();

        /// <summary>Les commandes d'un faux objet (réponses, journal, événements).</summary>
        public static Faux Derriere(object fauxObjet) => (Faux)fauxObjet;

        /// <summary>Apprend une réponse. Une propriété s'appelle « get_Nom ».</summary>
        public Faux Repondre(string methode, Func<object[], object> reponse) {
            reponses[methode] = reponse;
            return this;
        }

        public Faux Repondre(string methode, object valeur) => Repondre(methode, _ => valeur);

        public IReadOnlyList<Appel> Appels(string methode) => journal.Where(a => a.Nom == methode).ToList();
        public IReadOnlyList<Appel> TousLesAppels => journal.ToList();

        public int NbAbonnes(string evenement) {
            lock (abonnes) { return abonnes.TryGetValue(evenement, out var d) && d != null ? d.GetInvocationList().Length : 0; }
        }

        /// <summary>Lesquels de NOS écrans sont abonnés ? (la classe de base de N.I.N.A., DockableVM, s'abonne
        /// elle aussi et ne se désabonne jamais : on ne la compte pas)</summary>
        public string Abonnes(string evenement) {
            lock (abonnes) { return abonnes.TryGetValue(evenement, out var d) && d != null ? string.Join(", ", d.GetInvocationList().Select(a => a.Method.DeclaringType + "." + a.Method.Name).Where(n => !n.StartsWith("NINA.", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal)) : ""; }
        }

        public void Declencher(string evenement, object expediteur, object arguments) {
            Delegate d;
            lock (abonnes) { abonnes.TryGetValue(evenement, out d); }
            if (d == null) { return; }
            foreach (var a in d.GetInvocationList()) {
                try {
                    a.DynamicInvoke(expediteur, arguments);
                } catch (TargetInvocationException ex) when (ex.InnerException is DllNotFoundException
                    && a.Method.DeclaringType?.Namespace?.StartsWith("NINA.", StringComparison.Ordinal) == true) {
                    // Un abonné de N.I.N.A. lui-même, sans ses calculs de ciel (sur GitHub) : ce n'est pas lui qu'on teste
                }
            }
        }

        protected override object Invoke(MethodInfo methode, object[] arguments) {
            string nom = methode.Name;
            arguments ??= Array.Empty<object>();

            if (methode.IsSpecialName && arguments.Length == 1 && arguments[0] is Delegate abonne) {
                if (nom.StartsWith("add_")) {
                    lock (abonnes) { abonnes.TryGetValue(nom.Substring(4), out var d); abonnes[nom.Substring(4)] = Delegate.Combine(d, abonne); }
                    return null;
                }
                if (nom.StartsWith("remove_")) {
                    lock (abonnes) { abonnes.TryGetValue(nom.Substring(7), out var d); abonnes[nom.Substring(7)] = Delegate.Remove(d, abonne); }
                    return null;
                }
            }

            journal.Enqueue(new Appel { Nom = nom, Arguments = arguments });
            if (reponses.TryGetValue(nom, out var reponse)) { return reponse(arguments); }
            if (methode.IsSpecialName && nom.StartsWith("set_") && arguments.Length == 1) { proprietes[nom.Substring(4)] = arguments[0]; return null; }
            if (methode.IsSpecialName && nom.StartsWith("get_") && proprietes.TryGetValue(nom.Substring(4), out var valeur)) { return valeur; }
            return Vide(methode.ReturnType);
        }

        private static object Vide(Type type) {
            if (type == typeof(void)) { return null; }
            if (type == typeof(Task)) { return Task.CompletedTask; }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>)) {
                var contenu = type.GetGenericArguments()[0];
                return typeof(Task).GetMethod(nameof(Task.FromResult)).MakeGenericMethod(contenu)
                    .Invoke(null, new[] { contenu.IsValueType ? Activator.CreateInstance(contenu) : null });
            }
            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }
    }
}
