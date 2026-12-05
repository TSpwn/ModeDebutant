using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ModeDebutant.Soiree {

    /// <summary>
    /// Le « code de derrière » de la fenêtre « Ma soirée » : tout ce que le
    /// XAML ne sait pas faire seul.
    ///  - le ciel étoilé du fond (étoiles qui scintillent, étoile filante) ;
    ///  - le petit fondu quand on change d'étape ;
    ///  - la vie de la fenêtre : la croix la CACHE (elle se rouvre d'un
    ///    clic), et elle disparaît pour de bon avec N.I.N.A. ;
    ///  - la pastille, ce mini-rappel posé sur N.I.N.A. quand la grande
    ///    fenêtre est cachée derrière.
    ///
    /// Cette fenêtre est fabriquée sur le fil d'interface (SoireeLien.Ouvrir
    /// s'en assure) : ses minuteurs peuvent donc être créés normalement.
    /// </summary>
    public partial class SoireeFenetre : Window {

        private readonly SoireeVM cerveau;
        private readonly Random hasard = new Random();
        private readonly List<Ellipse> etoiles = new List<Ellipse>();
        private readonly DispatcherTimer minuteurFilante;
        private readonly DispatcherTimer minuteurPastille;
        private SoireePastille pastille;
        private bool fermetureReelle;
        private bool pastilleRenvoyee;
        private int ticsCachee;

        /// <summary>
        /// La molette au-dessus d'un champ de saisie ou d'une liste.
        ///
        /// Piège WPF : toute zone qui sait défiler (et un champ de saisie en
        /// cache une) avale la molette, même quand elle n'a rien à faire
        /// défiler. Le centre de la fenêtre resterait donc figé dès que la
        /// souris survole un champ. On rend ici la molette au centre, sauf
        /// si la petite zone survolée (la liste des cibles) peut encore
        /// défiler elle-même dans ce sens.
        /// </summary>
        private void QuandLaMoletteTourne(object sender, System.Windows.Input.MouseWheelEventArgs e) {
            // On remonte de l'élément survolé jusqu'à la première zone qui défile
            ScrollViewer interieur = null;
            for (var element = e.OriginalSource as DependencyObject; element != null && element != ZoneCentre;) {
                if (element is ScrollViewer zone) { interieur = zone; break; }
                // Un morceau de texte (Run) n'est pas un « Visual » : on passe par l'arbre logique
                element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
            }
            if (interieur == null) { return; }   // rien de spécial : le centre défile tout seul

            bool versLeBas = e.Delta < 0;
            bool peutEncore = versLeBas ? interieur.VerticalOffset < interieur.ScrollableHeight - 0.5 : interieur.VerticalOffset > 0.5;
            if (peutEncore) { return; }           // la liste défile d'abord

            // 48 pixels par cran : le pas habituel de WPF
            ZoneCentre.ScrollToVerticalOffset(ZoneCentre.VerticalOffset - e.Delta * 48.0 / 120.0);
            e.Handled = true;
        }

        public SoireeFenetre(SoireeVM cerveau) {
            this.cerveau = cerveau;
            InitializeComponent();
            DataContext = cerveau;

            Hero.RenderTransform = new TranslateTransform();
            Anneau.Animations = cerveau.Animations;
            SemerEtoiles();
            RetrouverPlace();

            cerveau.PropertyChanged += QuandCerveauChange;
            SourceInitialized += (s, e) => AssombrirBarreDeTitre();
            SizeChanged += (s, e) => PlacerEtoiles();
            IsVisibleChanged += (s, e) => RafraichirAnimations();
            StateChanged += (s, e) => RafraichirAnimations();
            Activated += (s, e) => pastilleRenvoyee = false;
            // La place est retenue dès qu'on quitte la fenêtre des yeux : à la
            // fermeture de N.I.N.A., il est trop tard (le profil est déjà enregistré).
            Deactivated += (s, e) => { RetenirPlace(); QuandOnPerdLaMain(); };

            // N.I.N.A. se ferme : cette fois on ferme pour de bon
            var nina = Application.Current?.MainWindow;
            if (nina != null) {
                nina.Closed += (s, e) => { fermetureReelle = true; try { Close(); } catch { } };
            }

            minuteurFilante = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(18) };
            minuteurFilante.Tick += (s, e) => LancerEtoileFilante();

            minuteurPastille = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(700) };
            minuteurPastille.Tick += (s, e) => RafraichirPastille();
            minuteurPastille.Start();
        }

        /// <summary>
        /// Affiche la fenêtre et la met devant (même si elle était réduite).
        /// « pleinEcran » : le raccourci du bureau la veut sur tout l'écran.
        /// </summary>
        public void Montrer(bool insister = false, bool pleinEcran = false) {
            // Agrandie AVANT d'être affichée : pas de saut de taille à l'écran
            if (pleinEcran) { WindowState = WindowState.Maximized; }
            if (!IsVisible) { Show(); }
            if (WindowState == WindowState.Minimized) { WindowState = WindowState.Normal; }
            Activate();
            if (pleinEcran) { PasserDevant(); }
            pastilleRenvoyee = false;
            ticsCachee = 0;

            // Au démarrage, N.I.N.A. finit de s'installer et repasse parfois
            // devant : on se remet devant, une seule fois, un peu plus tard.
            if (insister) {
                var rappel = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(2.5) };
                rappel.Tick += (s, e) => {
                    rappel.Stop();
                    if (IsVisible && RecouverteParNina()) { Activate(); }
                };
                rappel.Start();
            }
        }

        // ------------------------------------------------------------------
        // Rester devant
        //
        // Quand un bouton d'ici lance un pointage, N.I.N.A. ouvre sa petite
        // boîte « Slew and center »… et sa grande fenêtre repasse devant
        // celle-ci (Windows met toujours une boîte ET sa fenêtre mère devant).
        // On reprend donc la main, sauf dans trois cas :
        //  - c'est VOUS qui êtes allé voir N.I.N.A. (clic, Alt+Tab, barre des
        //    tâches, ou un lien « … dans N.I.N.A. » d'ici) ;
        //  - vous êtes parti dans un autre programme ;
        //  - N.I.N.A. attend une réponse (boîte « modale » : elle gèle les
        //    autres fenêtres) — on attend alors que vous ayez répondu.
        // ------------------------------------------------------------------

        private DispatcherTimer minuteurDevant;
        private int essaisDevant;
        private static DateTime departVouluJusqua;

        /// <summary>Un lien d'ici emmène dans N.I.N.A. : on ne reprendra pas la main.</summary>
        internal static void LaisserPasser() {
            departVouluJusqua = DateTime.Now.AddSeconds(2);
        }

        private void QuandOnPerdLaMain() {
            if (!IsVisible || WindowState == WindowState.Minimized || DateTime.Now < departVouluJusqua) { return; }
            // Un bouton de souris, Alt ou la touche Windows enfoncés : c'est un geste voulu
            if (Enfoncee(0x01) || Enfoncee(0x02) || Enfoncee(0x12) || Enfoncee(0x5B) || Enfoncee(0x5C)) { return; }
            // Le curseur est sur un autre programme (la barre des tâches, par exemple) : voulu aussi
            if (GetCursorPos(out POINT curseur)) {
                GetWindowThreadProcessId(WindowFromPoint(curseur), out uint proprietaire);
                if (proprietaire != (uint)Environment.ProcessId) { return; }
            }
            essaisDevant = 0;
            if (minuteurDevant == null) {
                minuteurDevant = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(150) };
                minuteurDevant.Tick += (s, e) => ReprendreLaMain();
            }
            minuteurDevant.Start();
        }

        private void ReprendreLaMain() {
            IntPtr devant = GetForegroundWindow();
            GetWindowThreadProcessId(devant, out uint proprietaire);
            bool abandon = IsActive || !IsVisible || WindowState == WindowState.Minimized
                || DateTime.Now < departVouluJusqua
                || (devant != IntPtr.Zero && proprietaire != (uint)Environment.ProcessId)   // parti dans un autre programme
                || ++essaisDevant > 2400;                                                   // 6 minutes : on n'insiste plus
            if (abandon) { minuteurDevant.Stop(); return; }
            // N.I.N.A. pose une question : sa boîte doit rester visible, on attend
            if (!IsWindowEnabled(new WindowInteropHelper(this).Handle)) { return; }
            minuteurDevant.Stop();
            Activate();
        }

        /// <summary>
        /// Pose la fenêtre au-dessus des autres, sans réclamer le clavier.
        ///
        /// Piège Windows : un programme qui n'est pas au premier plan n'a pas
        /// le droit de s'y mettre tout seul (Activate() fait seulement
        /// clignoter la barre des tâches). Or le raccourci du bureau nous
        /// réveille justement quand N.I.N.A. est derrière. On passe donc un
        /// instant « toujours au-dessus », puis on rend la place — sauf si
        /// vous avez demandé que la fenêtre y reste.
        /// </summary>
        private void PasserDevant() {
            try {
                IntPtr moi = new WindowInteropHelper(this).Handle;
                if (moi == IntPtr.Zero) { return; }
                const uint sansBouger = 0x0001 | 0x0002 | 0x0010;   // ni taille, ni place, ni clavier
                SetWindowPos(moi, new IntPtr(-1), 0, 0, 0, 0, sansBouger);                    // -1 : toujours au-dessus
                if (!Topmost) { SetWindowPos(moi, new IntPtr(-2), 0, 0, 0, 0, sansBouger); }  // -2 : fenêtre ordinaire
            } catch (Exception ex) { Logger.Debug("Mode Debutant : passer devant - " + ex.Message); }
        }

        /// <summary>true si cette touche (ou ce bouton de souris) est enfoncée en ce moment.</summary>
        private static bool Enfoncee(int touche) {
            return (GetAsyncKeyState(touche) & 0x8000) != 0;
        }

        /// <summary>La croix cache la fenêtre : elle garde ainsi tout son état.</summary>
        protected override void OnClosing(CancelEventArgs e) {
            RetenirPlace();
            if (!fermetureReelle) {
                e.Cancel = true;
                Hide();
                return;
            }
            minuteurFilante.Stop();
            minuteurPastille.Stop();
            minuteurDevant?.Stop();
            try { pastille?.Close(); } catch { }
            base.OnClosing(e);
        }

        // ------------------------------------------------------------------
        // Quand le cerveau change quelque chose qui demande un geste d'écran
        // ------------------------------------------------------------------

        private void QuandCerveauChange(object sender, PropertyChangedEventArgs e) {
            if (e.PropertyName == nameof(SoireeVM.EtapeAffichee)) {
                FondreHero();
            } else if (e.PropertyName == nameof(SoireeVM.Animations)) {
                Anneau.Animations = cerveau.Animations;
                Anneau.RafraichirRotation();
                RafraichirAnimations();
            }
        }

        /// <summary>Changement d'étape : le centre réapparaît en glissant un peu vers le haut.</summary>
        private void FondreHero() {
            if (!cerveau.Animations || !IsVisible) { return; }
            var doux = new CubicEase { EasingMode = EasingMode.EaseOut };
            Hero.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = doux });
            Hero.RenderTransform.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = doux });
        }

        // ------------------------------------------------------------------
        // Le ciel étoilé
        // ------------------------------------------------------------------

        /// <summary>
        /// Pose les étoiles une fois pour toutes. Chacune retient sa place en
        /// proportion de la fenêtre (dans Tag), pour suivre les
        /// redimensionnements.
        /// </summary>
        private void SemerEtoiles() {
            for (int i = 0; i < 130; i++) {
                double taille = hasard.NextDouble() < 0.12 ? 2.2 + hasard.NextDouble() * 1.2 : 0.9 + hasard.NextDouble() * 1.1;
                // Quelques étoiles légèrement bleutées ou dorées, comme en vrai
                double teinte = hasard.NextDouble();
                var couleur = teinte < 0.15 ? Color.FromRgb(0xBF, 0xD6, 0xFF) : teinte < 0.27 ? Color.FromRgb(0xFF, 0xE9, 0xC2) : Colors.White;
                var etoile = new Ellipse {
                    Width = taille, Height = taille,
                    Fill = new SolidColorBrush(couleur),
                    Opacity = 0.25 + hasard.NextDouble() * 0.6,
                    Tag = new Point(hasard.NextDouble(), hasard.NextDouble())
                };
                etoiles.Add(etoile);
                Ciel.Children.Add(etoile);
            }
            PlacerEtoiles();
        }

        private void PlacerEtoiles() {
            double largeur = ActualWidth > 0 ? ActualWidth : Width, hauteur = ActualHeight > 0 ? ActualHeight : Height;
            foreach (var etoile in etoiles) {
                var place = (Point)etoile.Tag;
                Canvas.SetLeft(etoile, place.X * largeur);
                Canvas.SetTop(etoile, place.Y * hauteur);
            }
        }

        private bool scintille;

        /// <summary>
        /// Les animations ne tournent que si la fenêtre se voit et que vous
        /// les voulez : N.I.N.A. a mieux à faire du processeur pendant une
        /// série de photos.
        /// </summary>
        private void RafraichirAnimations() {
            bool voulu = cerveau.Animations && IsVisible && WindowState != WindowState.Minimized;
            if (voulu == scintille) { return; }
            scintille = voulu;

            for (int i = 0; i < etoiles.Count; i++) {
                var etoile = etoiles[i];
                if (!voulu) { etoile.BeginAnimation(OpacityProperty, null); continue; }
                if (i % 3 != 0) { continue; }   // une étoile sur trois scintille, c'est assez
                var scintillement = new DoubleAnimation {
                    To = 0.08 + hasard.NextDouble() * 0.15,
                    Duration = TimeSpan.FromSeconds(1.6 + hasard.NextDouble() * 3.4),
                    BeginTime = TimeSpan.FromSeconds(hasard.NextDouble() * 4),
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                Timeline.SetDesiredFrameRate(scintillement, 12);
                etoile.BeginAnimation(OpacityProperty, scintillement);
            }

            if (voulu) { minuteurFilante.Start(); } else { minuteurFilante.Stop(); }
        }

        /// <summary>De temps en temps, une étoile filante traverse un coin du ciel.</summary>
        private void LancerEtoileFilante() {
            minuteurFilante.Interval = TimeSpan.FromSeconds(14 + hasard.NextDouble() * 30);
            if (!scintille || ActualWidth < 200) { return; }

            double x = ActualWidth * (0.15 + hasard.NextDouble() * 0.7);
            double y = ActualHeight * (0.03 + hasard.NextDouble() * 0.3);
            double angle = 18 + hasard.NextDouble() * 24;
            double course = 200 + hasard.NextDouble() * 200;

            var trainee = new Rectangle {
                Width = 110, Height = 1.6, RadiusX = 1, RadiusY = 1, Opacity = 0,
                Fill = new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), Colors.White, 0),
                RenderTransformOrigin = new Point(1, 0.5)
            };
            var glisse = new TranslateTransform();
            var transformations = new TransformGroup();
            transformations.Children.Add(new RotateTransform(angle));
            transformations.Children.Add(glisse);
            trainee.RenderTransform = transformations;
            Canvas.SetLeft(trainee, x);
            Canvas.SetTop(trainee, y);
            Ciel.Children.Add(trainee);

            double radians = angle * Math.PI / 180;
            var duree = TimeSpan.FromMilliseconds(850);
            var avance = new DoubleAnimation(0, course * Math.Cos(radians), duree) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
            var descend = new DoubleAnimation(0, course * Math.Sin(radians), duree) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
            var eclat = new DoubleAnimationUsingKeyFrames { Duration = duree };
            eclat.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
            eclat.KeyFrames.Add(new LinearDoubleKeyFrame(0.9, KeyTime.FromPercent(0.25)));
            eclat.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
            eclat.Completed += (s, e) => Ciel.Children.Remove(trainee);

            glisse.BeginAnimation(TranslateTransform.XProperty, avance);
            glisse.BeginAnimation(TranslateTransform.YProperty, descend);
            trainee.BeginAnimation(OpacityProperty, eclat);
        }

        // ------------------------------------------------------------------
        // La pastille : le mini-rappel posé sur N.I.N.A.
        // ------------------------------------------------------------------

        /// <summary>
        /// Montre la pastille quand la grande fenêtre ne se voit plus (fermée,
        /// réduite, ou passée derrière N.I.N.A.), et la retire sinon.
        /// </summary>
        private void RafraichirPastille() {
            try {
                var nina = Application.Current?.MainWindow;
                if (nina == null || fermetureReelle) { return; }

                bool cachee = !IsVisible || WindowState == WindowState.Minimized || RecouverteParNina();
                // Deux tics de suite avant de la montrer : pas de clignotement
                // pendant qu'une fenêtre passe devant l'autre.
                ticsCachee = cachee ? ticsCachee + 1 : 0;

                bool montrer = ticsCachee >= 2 && !pastilleRenvoyee && nina.IsVisible && nina.WindowState != WindowState.Minimized;
                if (montrer) {
                    if (pastille == null) {
                        pastille = new SoireePastille(cerveau, () => pastilleRenvoyee = true) { Owner = nina };
                    }
                    if (!pastille.IsVisible) { pastille.MontrerPres(nina); } else { pastille.Suivre(nina); }
                } else if (pastille != null && pastille.IsVisible) {
                    pastille.Hide();
                }
            } catch (Exception ex) {
                Logger.Debug("Mode Debutant : pastille - " + ex.Message);
            }
        }

        /// <summary>
        /// true = une fenêtre de N.I.N.A. est posée DEVANT la nôtre et en cache
        /// au moins un tiers. Windows énumère ses fenêtres de la plus haute
        /// à la plus basse de la pile : on les parcourt jusqu'à tomber sur la
        /// nôtre ; tout ce qu'on a croisé avant est au-dessus d'elle.
        /// </summary>
        private bool RecouverteParNina() {
            IntPtr moi = new WindowInteropHelper(this).Handle;
            if (moi == IntPtr.Zero || !GetWindowRect(moi, out RECT ici)) { return false; }
            long surface = (long)(ici.Right - ici.Left) * (ici.Bottom - ici.Top);
            if (surface <= 0) { return false; }
            IntPtr laPastille = pastille != null ? new WindowInteropHelper(pastille).Handle : IntPtr.Zero;
            uint nous = (uint)Environment.ProcessId;
            bool recouverte = false;

            EnumWindows((fenetre, inutile) => {
                if (fenetre == moi) { return false; }                      // on est arrivé à nous : fini
                if (fenetre == laPastille || !IsWindowVisible(fenetre) || IsIconic(fenetre)) { return true; }
                GetWindowThreadProcessId(fenetre, out uint processus);
                if (processus != nous || !GetWindowRect(fenetre, out RECT la)) { return true; }
                long largeur = Math.Min(ici.Right, la.Right) - Math.Max(ici.Left, la.Left);
                long hauteur = Math.Min(ici.Bottom, la.Bottom) - Math.Max(ici.Top, la.Top);
                if (largeur > 0 && hauteur > 0 && largeur * hauteur * 3 >= surface) { recouverte = true; return false; }
                return true;
            }, IntPtr.Zero);
            return recouverte;
        }

        // ------------------------------------------------------------------
        // La place de la fenêtre, retenue d'une fois sur l'autre
        // ------------------------------------------------------------------

        private void RetenirPlace() {
            try {
                if (WindowState != WindowState.Normal) { return; }
                string place = string.Join(";", new[] { Left, Top, Width, Height }
                    .Select(v => v.ToString("0", CultureInfo.InvariantCulture)));
                if (place != SoireeLien.Place) { SoireeLien.Place = place; }
            } catch (Exception ex) { Logger.Debug("Mode Debutant : place de la fenetre - " + ex.Message); }
        }

        private void RetrouverPlace() {
            try {
                var morceaux = (SoireeLien.Place ?? "").Split(';');
                if (morceaux.Length != 4) { return; }
                var v = morceaux.Select(m => double.Parse(m, CultureInfo.InvariantCulture)).ToArray();
                // On ne la remet à sa place que si cette place est encore sur un écran
                var ecrans = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                var voulue = new Rect(v[0], v[1], Math.Max(MinWidth, v[2]), Math.Max(MinHeight, v[3]));
                if (!ecrans.Contains(new Point(voulue.Left + 80, voulue.Top + 20))) { return; }
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = voulue.Left; Top = voulue.Top; Width = voulue.Width; Height = voulue.Height;
            } catch (Exception ex) { Logger.Debug("Mode Debutant : place de la fenetre - " + ex.Message); }
        }

        // ------------------------------------------------------------------
        // Un peu de Windows « à la main »
        // ------------------------------------------------------------------

        /// <summary>
        /// Demande à Windows une barre de titre sombre, de la couleur du ciel
        /// (sinon elle reste blanche au-dessus d'une fenêtre bleu nuit).
        /// Sans effet, et sans erreur, sur un Windows qui ne connaît pas.
        /// </summary>
        private void AssombrirBarreDeTitre() {
            try {
                IntPtr poignee = new WindowInteropHelper(this).Handle;
                int oui = 1;
                DwmSetWindowAttribute(poignee, 20, ref oui, sizeof(int));       // mode sombre
                int couleur = 0x00140906;                                       // #060914, écrit à l'envers (BGR)
                DwmSetWindowAttribute(poignee, 35, ref couleur, sizeof(int));   // couleur de la barre (Windows 11)
            } catch (Exception ex) { Logger.Debug("Mode Debutant : barre de titre - " + ex.Message); }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr fenetre, int attribut, ref int valeur, int taille);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetWindowRect(IntPtr fenetre, out RECT rectangle);

        private delegate bool PourChaqueFenetre(IntPtr fenetre, IntPtr inutile);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(PourChaqueFenetre rappel, IntPtr inutile);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr fenetre);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr fenetre);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr fenetre, out uint processus);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr fenetre, IntPtr apres, int x, int y, int largeur, int hauteur, uint options);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowEnabled(IntPtr fenetre);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int touche);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT point);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT point);

        [StructLayout(LayoutKind.Sequential)]
        internal struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }
    }
}
