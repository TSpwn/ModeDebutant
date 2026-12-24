using NINA.Core.Utility;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ModeDebutant.Soiree {

    /// <summary>
    /// Le « code de derrière » de la fenêtre « Ma soirée » : tout ce que le
    /// XAML ne sait pas faire seul.
    ///  - s'adapter à la place : Compacte, Etroite et Large, lues par l'écran ;
    ///  - la vision de nuit : toutes les couleurs échangées d'un coup ;
    ///  - le petit fondu quand on change d'étape, celui du bas des zones qui
    ///    défilent, et le clavier dans le volet (Échap le ferme) ;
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
        private readonly DispatcherTimer minuteurPastille;
        private SoireePastille pastille;
        private bool fermetureReelle;
        private DispatcherTimer rappel;         // « repasse devant » une fois, après le démarrage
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
        private void QuandLaMoletteTourne(object sender, MouseWheelEventArgs e) {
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

            ChoisirPalette();
            RetrouverPlace();
            MesurerPlace();

            cerveau.PropertyChanged += QuandCerveauChange;
            SourceInitialized += (s, e) => AssombrirBarreDeTitre();
            SizeChanged += (s, e) => MesurerPlace();
            Activated += (s, e) => pastilleRenvoyee = false;
            // La place est retenue dès qu'on quitte la fenêtre des yeux : à la
            // fermeture de N.I.N.A., il est trop tard (le profil est déjà enregistré).
            Deactivated += (s, e) => { RetenirPlace(); QuandOnPerdLaMain(); };

            // N.I.N.A. se ferme : cette fois on ferme pour de bon
            var nina = Application.Current?.MainWindow;
            if (nina != null) {
                nina.Closed += QuandNinaSeFerme;
            }

            minuteurPastille = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(700) };
            minuteurPastille.Tick += (s, e) => RafraichirPastille();
            minuteurPastille.Start();
        }

        private void QuandNinaSeFerme(object sender, EventArgs e) => FermerPourDeBon();

        /// <summary>N.I.N.A. se ferme : la croix cache la fenêtre, ceci la ferme vraiment.</summary>
        public void FermerPourDeBon() {
            if (fermetureReelle) { return; }
            fermetureReelle = true;
            try { Close(); } catch (Exception ex) { Logger.Debug("Mode Debutant : fermeture - " + ex.Message); }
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
                rappel?.Stop();
                rappel = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(2.5) };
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
            departVouluJusqua = DateTime.UtcNow.AddSeconds(2);
        }

        private void QuandOnPerdLaMain() {
            if (!IsVisible || WindowState == WindowState.Minimized || DateTime.UtcNow < departVouluJusqua) { return; }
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
                || DateTime.UtcNow < departVouluJusqua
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
            minuteurPastille.Stop();
            minuteurDevant?.Stop();
            rappel?.Stop();
            cerveau.PropertyChanged -= QuandCerveauChange;
            var nina = Application.Current?.MainWindow;
            if (nina != null) { nina.Closed -= QuandNinaSeFerme; }
            try { pastille?.Close(); } catch (Exception ex) { Logger.Debug("Mode Debutant : pastille - " + ex.Message); }
            base.OnClosing(e);
        }

        // ------------------------------------------------------------------
        // Quand le cerveau change quelque chose qui demande un geste d'écran
        // ------------------------------------------------------------------

        /// <summary>La ligne choisie (la caméra du profil, la cible retenue) vient se montrer dans la partie visible de sa liste.</summary>
        private void QuandOnChoisit(object sender, SelectionChangedEventArgs e) {
            if (sender is not ListBox liste || liste.SelectedItem == null) { return; }
            // Un peu plus tard : la liste vient peut-être d'être remplie, ses lignes ne sont pas encore dessinées
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { if (liste.SelectedItem != null) { liste.ScrollIntoView(liste.SelectedItem); } }));
        }

        // Changer d'appareil déconnecte l'ancien : on attend un clic, Entrée ou
        // Espace. Les flèches du clavier ne font que se promener dans la liste.
        private void QuandOnCliqueUnAppareil(object sender, MouseButtonEventArgs e) =>
            ValiderAppareil(ItemsControl.ContainerFromElement((ListBox)sender, (DependencyObject)e.OriginalSource) as ListBoxItem);

        private void QuandOnValideUnAppareil(object sender, KeyEventArgs e) {
            if (e.Key != Key.Enter && e.Key != Key.Space) { return; }
            e.Handled = true;
            var liste = (ListBox)sender;
            ValiderAppareil(ItemsControl.ContainerFromElement(liste, (DependencyObject)e.OriginalSource) as ListBoxItem
                ?? liste.ItemContainerGenerator.ContainerFromItem(liste.SelectedItem) as ListBoxItem);
        }

        private void ValiderAppareil(ListBoxItem ligne) {
            if (ligne?.DataContext is AppareilPropose appareil) { cerveau.AppareilChoisi = appareil; }
        }

        private void QuandCerveauChange(object sender, PropertyChangedEventArgs e) {
            if (e.PropertyName == nameof(SoireeVM.EtapeAffichee)) {
                ZoneCentre.ScrollToTop();
                Mouvement.Entrer(Hero, 0, 12);
            } else if (e.PropertyName == nameof(SoireeVM.Palette)) {
                ChoisirPalette();
                AssombrirBarreDeTitre();
            } else if (e.PropertyName == nameof(SoireeVM.VoletOuvert)) {
                QuandLeVoletBouge();
            }
        }

        // ------------------------------------------------------------------
        // La place disponible
        //
        // L'écran (XAML) se règle sur ces trois propriétés : il range autrement
        // quand la fenêtre est petite, sans qu'on ait à toucher au code.
        // ------------------------------------------------------------------

        /// <summary>Peu de hauteur : marges réduites, la frise de la nuit se retire.</summary>
        public static readonly DependencyProperty CompacteProperty = DependencyProperty.Register(nameof(Compacte), typeof(bool), typeof(SoireeFenetre), new PropertyMetadata(false));
        public bool Compacte { get => (bool)GetValue(CompacteProperty); private set => SetValue(CompacteProperty, value); }

        /// <summary>Peu de largeur : les étapes du haut se serrent.</summary>
        public static readonly DependencyProperty EtroiteProperty = DependencyProperty.Register(nameof(Etroite), typeof(bool), typeof(SoireeFenetre), new PropertyMetadata(false));
        public bool Etroite { get => (bool)GetValue(EtroiteProperty); private set => SetValue(EtroiteProperty, value); }

        /// <summary>Assez de largeur pour écrire « Vision de nuit » à côté de la lune.</summary>
        public static readonly DependencyProperty LargeProperty = DependencyProperty.Register(nameof(Large), typeof(bool), typeof(SoireeFenetre), new PropertyMetadata(false));
        public bool Large { get => (bool)GetValue(LargeProperty); private set => SetValue(LargeProperty, value); }

        private void MesurerPlace() {
            double largeur = ActualWidth > 0 ? ActualWidth : Width, hauteur = ActualHeight > 0 ? ActualHeight : Height;
            Compacte = hauteur < 700;
            Etroite = largeur < 1100;
            Large = largeur >= 1160;
        }

        /// <summary>
        /// Une zone défile : son bas s'estompe tant qu'il reste quelque chose
        /// dessous (sinon on croit que la page s'arrête là). La zone désigne
        /// elle-même son voile, dans Tag.
        /// </summary>
        private void QuandCaDefile(object sender, ScrollChangedEventArgs e) {
            // Une petite zone à l'intérieur prévient aussi la grande : chacun ne s'occupe que de soi
            if (!(e.OriginalSource is ScrollViewer zone) || (sender is ScrollViewer && sender != zone)) { return; }
            bool reste = zone.IsVisible && zone.ViewportHeight > 90 && zone.ScrollableHeight - zone.VerticalOffset > 2;
            if (!reste) { zone.OpacityMask = null; return; }
            // Le bas devient transparent : on voit le ciel derrière, quelle que soit sa couleur
            var masque = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, zone.ActualHeight - 44), EndPoint = new Point(0, zone.ActualHeight) };
            masque.GradientStops.Add(new GradientStop(Colors.Black, 0));
            masque.GradientStops.Add(new GradientStop(Color.FromArgb(20, 0, 0, 0), 1));
            masque.Freeze();
            zone.OpacityMask = masque;
        }

        // ------------------------------------------------------------------
        // Les ambiances et la vision de nuit : on échange la palette, tout l'écran suit
        // ------------------------------------------------------------------

        private void ChoisirPalette() {
            // La PREMIÈRE ressource de la fenêtre est la palette (voir l'en-tête du XAML)
            Resources.MergedDictionaries[0] = Palette(cerveau.Palette);
        }

        /// <summary>Les couleurs de « Ma soirée » : la pastille prend les mêmes.</summary>
        internal static ResourceDictionary Palette(string nom) =>
            new ResourceDictionary { Source = new Uri("pack://application:,,,/ModeDebutant;component/Theme/" + nom + ".xaml") };

        // ------------------------------------------------------------------
        // Le volet
        // ------------------------------------------------------------------

        private IInputElement avantVolet;

        /// <summary>Le clavier entre dans le volet quand il s'ouvre, et revient où il était quand il se ferme.</summary>
        private void QuandLeVoletBouge() {
            if (cerveau.VoletOuvert) {
                avantVolet = Keyboard.FocusedElement;
                ZoneVolet.ScrollToTop();
                // Après le dessin : un élément encore invisible refuse le clavier
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (cerveau.VoletOuvert) { CroixVolet.Focus(); } }));
            } else {
                avantVolet?.Focus();
                avantVolet = null;
            }
        }

        /// <summary>Échap ferme le volet.</summary>
        protected override void OnPreviewKeyDown(KeyEventArgs e) {
            if (e.Key == Key.Escape && cerveau.VoletOuvert) { cerveau.FermerVoletCommand.Execute(null); e.Handled = true; }
            base.OnPreviewKeyDown(e);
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
        /// Demande à Windows une barre de titre de la couleur de la fenêtre
        /// (sinon elle reste blanche au-dessus d'une fenêtre sombre).
        /// Sans effet, et sans erreur, sur un Windows qui ne connaît pas.
        /// </summary>
        private void AssombrirBarreDeTitre() {
            try {
                IntPtr poignee = new WindowInteropHelper(this).Handle;
                var fond = (TryFindResource("Md.Fond2") as SolidColorBrush)?.Color ?? Colors.Black;
                int sombre = Nuancier.Contraste(Colors.White, fond) > 4.5 ? 1 : 0;
                DwmSetWindowAttribute(poignee, 20, ref sombre, sizeof(int));    // titre blanc sur sombre, ou noir sur clair
                // La couleur de la fenêtre, écrite à l'envers (bleu, vert, rouge)
                int couleur = fond.R | fond.G << 8 | fond.B << 16;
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
