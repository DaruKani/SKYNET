using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using WindBot.Game.AI;

namespace WindBot.RoomLauncher
{
    public partial class RoomWindow : Window
    {
        private readonly List<Bot> _roster;
        private readonly Random _random = new Random();
        private readonly Dictionary<Bot, RoomSession> _active = new Dictionary<Bot, RoomSession>();
        private readonly string _favoritesPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindBot", "favorites.txt");
        private bool _closing;

        [STAThread]
        public static void Main()
        {
            try
            {
                var app = new Application();
                app.Run(new RoomWindow());
            }
            catch (Exception error)
            {
                MessageBox.Show(error.GetBaseException().Message, "WindBot could not start",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public RoomWindow()
        {
            Directory.SetCurrentDirectory(Path.GetDirectoryName(typeof(RoomWindow).Assembly.Location));
            Config.Load(new string[0]);
            DecksManager.Init();
            _roster = Roster.Read();
            InitializeComponent();
            var defaults = new WindBotInfo();
            Host.Text = defaults.Host;
            Port.Text = defaults.Port.ToString();
            ShowStatus("Open a room in MDPro4, then choose a bot and click Join room.");
            try
            {
                if (File.Exists(_favoritesPath))
                {
                    var favorites = new HashSet<string>(File.ReadAllLines(_favoritesPath));
                    foreach (Bot bot in _roster)
                        bot.Favorite = favorites.Contains(bot.Deck);
                }
            }
            catch (IOException) { ShowStatus("Could not read favorites.", true); }
            catch (UnauthorizedAccessException) { ShowStatus("Could not read favorites.", true); }

            foreach (string title in new[] { "All", "LV 1", "LV 2", "LV 3", "LV 4", "LV 5", "Local" })
            {
                var filter = new RadioButton
                {
                    Content = title,
                    FontSize = 12,
                    Padding = new Thickness(4, 5, 4, 5),
                    IsChecked = title == "All",
                    ToolTip = title == "Local" ? "Unfinished decks outside the Solo list" : title
                };
                filter.Click += FilterChanged;
                Filters.Children.Add(filter);
            }
            RefreshBots();
            SelectBot(_roster.FirstOrDefault(b => b.Favorite && !b.Rush) ??
                _roster.FirstOrDefault(b => b.Deck == "TheCrimsonKing"));
            Loaded += (sender, args) =>
            {
                SelectBot(Bots.SelectedItem as Bot);
                Search.Focus();
            };
        }

        private void ToggleFavorite(object sender, RoutedEventArgs args)
        {
            var star = (ToggleButton)sender;
            ((Bot)star.DataContext).Favorite = star.IsChecked == true;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_favoritesPath));
                File.WriteAllLines(_favoritesPath, _roster.Where(b => b.Favorite).Select(b => b.Deck));
            }
            catch (IOException) { ShowStatus("Could not save favorites.", true); }
            catch (UnauthorizedAccessException) { ShowStatus("Could not save favorites.", true); }
            if (Favorites.IsChecked == true)
                RefreshBots();
        }

        private void FilterChanged(object sender, RoutedEventArgs args)
        {
            if (sender == Standard || sender == Rush)
                ((RadioButton)Filters.Children[0]).IsChecked = true;
            RefreshBots();
        }

        private void SearchChanged(object sender, TextChangedEventArgs args)
        {
            Hint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Clear.Visibility = Search.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            RefreshBots();
        }

        private void ClearSearch(object sender, RoutedEventArgs args)
        {
            Search.Clear();
            Search.Focus();
        }

        private void RefreshBots()
        {
            bool rush = Rush.IsChecked == true;
            var filters = Filters.Children.Cast<RadioButton>().ToList();
            foreach (RadioButton button in filters)
            {
                string badge = button.Content.ToString().ToUpperInvariant();
                button.Visibility = badge == "ALL" || _roster.Any(b => b.Rush == rush && b.Badge == badge)
                    ? Visibility.Visible : Visibility.Collapsed;
            }
            string level = filters.First(f => f.IsChecked == true).Content.ToString().ToUpperInvariant();
            string query = Bot.Normalize(Search.Text);
            var results = _roster.Where(b => b.Rush == rush && (level == "ALL" || level == b.Badge)
                && (Favorites.IsChecked != true || b.Favorite) && b.SearchKey.Contains(query)).ToList();
            Count.Text = results.Count.ToString();
            Empty.Text = results.Count > 0 ? "" : Favorites.IsChecked == true
                ? "No favorites here. Turn off the star filter to see other bots."
                : "No matching bots. Try another name or level.";
            Empty.Visibility = results.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            var selected = Bots.SelectedItem as Bot;
            Bots.ItemsSource = results;
            SelectBot(selected != null && results.Contains(selected) ? selected : results.FirstOrDefault());
            UpdateSelection();
        }

        private void SelectBot(Bot bot)
        {
            if (bot == null)
                return;
            Bots.SelectedItem = bot;
            Bots.ScrollIntoView(bot);
        }

        private void Shuffle(object sender, RoutedEventArgs args)
        {
            var choices = Bots.Items.Cast<Bot>().Where(b => b != Bots.SelectedItem && !_active.ContainsKey(b)).ToList();
            if (choices.Count > 0)
                SelectBot(choices[_random.Next(choices.Count)]);
        }

        private void SelectedBotChanged(object sender, SelectionChangedEventArgs args)
        {
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            var bot = Bots.SelectedItem as Bot;
            bool busy = bot != null && _active.ContainsKey(bot);
            Badge.Text = bot == null ? "NO SELECTION" :
                (bot.Rush ? "RUSH" : "STANDARD") + "    /    " + (bot.Badge == "LOCAL" ? "LOCAL TEST" : bot.Badge);
            Chosen.Text = bot == null ? "Choose a bot" : bot.Title;
            Composition.ToolTip = bot == null ? null : "Plays as " + bot.Name;
            bool available = bot != null;
            try
            {
                Composition.Text = bot == null ? "" : bot.Composition();
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Composition.Text = "Cannot read the deck file.";
                available = false;
            }
            Join.IsEnabled = available && !busy;
            ShuffleButton.IsEnabled = Bots.Items.Cast<Bot>().Any(b => b != bot && !_active.ContainsKey(b));
            JoinText.Text = busy ? "Already active" : "Join room";
            Formats.IsEnabled = _active.Count == 0;
        }

        private void KeyPressed(object sender, KeyEventArgs args)
        {
            if (args.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                Search.Focus();
                Search.SelectAll();
            }
            else if (args.Key == Key.Escape)
                ClearSearch(sender, args);
            else if (args.Key == Key.Down && Search.IsKeyboardFocused && Bots.SelectedItem != null)
            {
                Bots.Focus();
                var row = Bots.ItemContainerGenerator.ContainerFromItem(Bots.SelectedItem) as ListBoxItem;
                row?.Focus();
            }
            else
                return;
            args.Handled = true;
        }

        private void ShowStatus(string message, bool error = false)
        {
            Status.Text = message;
            Status.Foreground = error ? Brushes.LightSalmon : (Brush)FindResource("Muted");
        }

        private async void JoinRoom(object sender, RoutedEventArgs args)
        {
            var bot = Bots.SelectedItem as Bot;
            if (bot == null || _active.ContainsKey(bot))
                return;
            string host = Host.Text.Trim();
            int port;
            if (Uri.CheckHostName(host) == UriHostNameType.Unknown || host.Length > 254)
            {
                ShowStatus("Enter a host name or IP address without a port.", true);
                Host.Focus();
                return;
            }
            if (!int.TryParse(Port.Text, out port) || port < 1 || port > 65535)
            {
                ShowStatus("Use a port between 1 and 65535.", true);
                Port.Focus();
                return;
            }
            if (Password.Password.Length > 19)
            {
                ShowStatus("The room password must fit in 19 UTF-16 characters.", true);
                Password.Focus();
                return;
            }

            var session = new RoomSession(bot, host, port, Password.Password);
            _active.Add(bot, session);
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var leave = new Button { Content = "Leave", ToolTip = "Disconnect " + bot.Title };
            var state = new TextBlock
            {
                Text = "Connecting", Foreground = (Brush)FindResource("Accent"), FontSize = 12,
                Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center
            };
            leave.Click += (s, e) =>
            {
                leave.IsEnabled = false;
                session.Leave();
            };
            DockPanel.SetDock(leave, Dock.Right);
            DockPanel.SetDock(state, Dock.Right);
            row.Children.Add(leave);
            row.Children.Add(state);
            row.Children.Add(new TextBlock
            {
                Text = bot.Title, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13,
                ToolTip = bot.Title + " · " + host + ":" + port, VerticalAlignment = VerticalAlignment.Center
            });
            Sessions.Children.Insert(0, row);
            ShowStatus("Active bots");
            UpdateSelection();
            try
            {
                var progress = new Progress<string>(text => state.Text = text);
                string result = await session.Play(progress);
                ShowStatus(bot.Title + " · " + result, session.Failed);
            }
            catch (Exception error)
            {
                ShowStatus("Could not start " + bot.Title + ". " + error.GetBaseException().Message, true);
            }
            finally
            {
                Sessions.Children.Remove(row);
                _active.Remove(bot);
                UpdateSelection();
                if (_closing && _active.Count == 0)
                    Close();
            }
        }

        private void WindowClosing(object sender, CancelEventArgs args)
        {
            if (_active.Count == 0)
                return;
            args.Cancel = true;
            if (_closing || MessageBox.Show(this, "Disconnect all bots in this window and close?",
                "WindBot", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            // A room may have closed while the confirmation dialog was open.
            if (_active.Count == 0)
            {
                args.Cancel = false;
                return;
            }
            _closing = true;
            IsEnabled = false;
            foreach (RoomSession session in _active.Values)
                session.Leave();
        }
    }
}
