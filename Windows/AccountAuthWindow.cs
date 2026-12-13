using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CS2CompReady.Services;

namespace CS2CompReady.Windows
{
    public class AccountAuthWindow : Window
    {
        private readonly AccountAuthService _authService;
        private readonly Action<SavedUserAccount> _onSignedIn;

        private bool _isRegisterMode;
        private bool _suppressEmailAutoFill;
        public SavedUserAccount? SignedInAccount { get; private set; }
        private readonly Button _tabLoginBtn;
        private readonly Button _tabRegisterBtn;

        private readonly StackPanel _savedAccountsHost;
        private readonly TextBlock _savedAccountsHeader;
        private readonly StackPanel _nameRow;
        private readonly TextBox _txtName;
        private readonly TextBox _txtEmail;
        private readonly PasswordBox _pwdBox;
        private readonly StackPanel _confirmPwdRow;
        private readonly PasswordBox _pwdConfirmBox;
        private readonly CheckBox _chkRememberMe;
        private readonly CheckBox _chkRememberPassword;
        private readonly TextBlock _txtError;
        private readonly Button _btnPrimarySubmit;
        private readonly Button _btnGoogleQuick;

        public AccountAuthWindow(AccountAuthService authService, Action<SavedUserAccount> onSignedIn)
        {
            _authService = authService;
            _onSignedIn = onSignedIn;

            Title = "Аккаунт BoostLab — Вход, Регистрация и Google";
            Width = 500;
            Height = 640;
            MinWidth = 460;
            MinHeight = 580;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x19));
            Foreground = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));

            var outer = new Border
            {
                Margin = new Thickness(14),
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x1B, 0x2E)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18)
            };

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var root = new StackPanel();

            // Заголовок
            var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            headerPanel.Children.Add(new TextBlock
            {
                Text = "АККАУНТ BOOSTLAB И GOOGLE ПРОФИЛЬ",
                Foreground = new SolidColorBrush(Color.FromRgb(0x60, 0xA5, 0xFA)),
                FontSize = 14,
                FontWeight = FontWeights.Bold
            });
            headerPanel.Children.Add(new TextBlock
            {
                Text = "Создание, вход и сохранение профилей ПК на этом компьютере",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 11.5,
                Margin = new Thickness(0, 3, 0, 0)
            });
            root.Children.Add(headerPanel);

            // Переключатель Вход / Регистрация
            var tabsGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            tabsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tabsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            tabsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _tabLoginBtn = new Button
            {
                Content = "🔐 Вход",
                Height = 36,
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                BorderThickness = new Thickness(1)
            };
            _tabLoginBtn.Click += (_, _) => SwitchMode(register: false);
            Grid.SetColumn(_tabLoginBtn, 0);

            _tabRegisterBtn = new Button
            {
                Content = "✨ Регистрация",
                Height = 36,
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                BorderThickness = new Thickness(1)
            };
            _tabRegisterBtn.Click += (_, _) => SwitchMode(register: true);
            Grid.SetColumn(_tabRegisterBtn, 2);

            tabsGrid.Children.Add(_tabLoginBtn);
            tabsGrid.Children.Add(_tabRegisterBtn);
            root.Children.Add(tabsGrid);

            // Список сохранённых аккаунтов
            _savedAccountsHeader = new TextBlock
            {
                Text = "СОХРАНЁННЫЕ АККАУНТЫ (нажмите для подстановки):",
                Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            root.Children.Add(_savedAccountsHeader);

            _savedAccountsHost = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            root.Children.Add(_savedAccountsHost);

            // Форма
            _nameRow = new StackPanel { Margin = new Thickness(0, 0, 0, 9), Visibility = Visibility.Collapsed };
            _nameRow.Children.Add(MakeFieldLabel("Имя или игровой ник:"));
            _txtName = MakeTextBox("Например: PlayerOne");
            _nameRow.Children.Add(_txtName);
            root.Children.Add(_nameRow);

            var emailRow = new StackPanel { Margin = new Thickness(0, 0, 0, 9) };
            emailRow.Children.Add(MakeFieldLabel("Google почта / Email:"));
            _txtEmail = MakeTextBox("name@gmail.com");
            _txtEmail.TextChanged += TxtEmail_TextChanged;
            emailRow.Children.Add(_txtEmail);
            root.Children.Add(emailRow);

            var pwdRow = new StackPanel { Margin = new Thickness(0, 0, 0, 9) };
            pwdRow.Children.Add(MakeFieldLabel("Пароль:"));
            _pwdBox = MakePasswordBox();
            pwdRow.Children.Add(_pwdBox);
            root.Children.Add(pwdRow);

            _confirmPwdRow = new StackPanel { Margin = new Thickness(0, 0, 0, 9), Visibility = Visibility.Collapsed };
            _confirmPwdRow.Children.Add(MakeFieldLabel("Подтвердите пароль:"));
            _pwdConfirmBox = MakePasswordBox();
            _confirmPwdRow.Children.Add(_pwdConfirmBox);
            root.Children.Add(_confirmPwdRow);

            // Чекбоксы Запомнить меня / Запомнить пароль
            var checksBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x19)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0x30, 0x4A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var checksStack = new StackPanel();
            _chkRememberMe = new CheckBox
            {
                IsChecked = true,
                Content = "Запомнить меня (автовход при запуске программы)",
                Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            _chkRememberPassword = new CheckBox
            {
                IsChecked = true,
                Content = "Запомнить пароль (шифрование Windows DPAPI)",
                Foreground = new SolidColorBrush(Color.FromRgb(0x93, 0xC5, 0xFD)),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            checksStack.Children.Add(_chkRememberMe);
            checksStack.Children.Add(_chkRememberPassword);
            checksBorder.Child = checksStack;
            root.Children.Add(checksBorder);

            _txtError = new TextBlock
            {
                Visibility = Visibility.Collapsed,
                Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            };
            root.Children.Add(_txtError);

            _btnPrimarySubmit = new Button
            {
                Height = 40,
                Content = "🔐 Войти в аккаунт",
                Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                FontSize = 12.5,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 8)
            };
            _btnPrimarySubmit.Click += BtnPrimarySubmit_Click;
            root.Children.Add(_btnPrimarySubmit);

            _btnGoogleQuick = new Button
            {
                Height = 40,
                Content = "G   Войти / Привязать через Google",
                Background = Brushes.White,
                Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x19)),
                FontWeight = FontWeights.Bold,
                FontSize = 12.5,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 10)
            };
            _btnGoogleQuick.Click += BtnGoogleQuick_Click;
            root.Children.Add(_btnGoogleQuick);

            var securityNote = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x0C, 0x24, 0x1C)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10)
            };
            securityNote.Child = new TextBlock
            {
                Text = "🛡 Хэш пароля защищён PBKDF2-SHA256, а сохранённый пароль — системным шифрованием Windows DPAPI для текущего пользователя.",
                Foreground = new SolidColorBrush(Color.FromRgb(0x6E, 0xE7, 0xB7)),
                FontSize = 10.5,
                TextWrapping = TextWrapping.Wrap
            };
            root.Children.Add(securityNote);

            scroll.Content = root;
            outer.Child = scroll;
            Content = outer;

            AttachPlainTooltips();
            Closed += (_, _) =>
            {
                if (SignedInAccount != null)
                {
                    _onSignedIn(SignedInAccount);
                }
            };

            SwitchMode(register: false);
            RefreshSavedAccounts();
        }

        private void AttachPlainTooltips()
        {
            HumanTooltipService.Attach(_tabLoginBtn, "Вход в свой профиль", "Переключает форму на вход в уже созданный аккаунт по почте и паролю. Настройки компьютера при этом не меняются.");
            HumanTooltipService.Attach(_tabRegisterBtn, "Создать новый аккаунт", "Переключает форму на регистрацию нового профиля, чтобы программа запоминала настройки именно для вас.");
            HumanTooltipService.Attach(_txtName, "Ваше имя или игровой ник", "Введите удобное имя (например, ваш ник в CS2). Оно будет отображаться в карточке профиля слева.");
            HumanTooltipService.Attach(_txtEmail, "Электронная почта (Email)", "Укажите почту для входа или привязки профиля. Если пароль уже был сохранён, он подставится автоматически.");
            HumanTooltipService.Attach(_pwdBox, "Пароль от профиля", "Пароль для защиты вашего локального профиля на этом компьютере. Хранится только у вас в зашифрованном виде.");
            HumanTooltipService.Attach(_pwdConfirmBox, "Повтор пароля", "Введите тот же пароль ещё раз, чтобы убедиться, что не было опечатки.");
            HumanTooltipService.Attach(_chkRememberMe, "Запомнить меня (автовход)", "Программа сразу откроет ваш профиль при следующем запуске без повторного ввода логина. Можно выключить в любой момент.");
            HumanTooltipService.Attach(_chkRememberPassword, "Запомнить пароль (безопасное шифрование)", "Сохраняет пароль в зашифрованном виде на этом компьютере, чтобы потом заходить в профиль одним нажатием.");
            HumanTooltipService.Attach(_btnPrimarySubmit, "Войти или создать профиль", "Выполняет вход в аккаунт (или создаёт новый) и сохраняет привязку вашего ПК без перезагрузки.");
            HumanTooltipService.Attach(_btnGoogleQuick, "Быстрый вход через Google", "Позволяет войти по вашей Google-почте даже без ввода пароля и привязать настройки ПК к профилю.");
        }

        private void SwitchMode(bool register)
        {
            _isRegisterMode = register;
            _txtError.Visibility = Visibility.Collapsed;

            _nameRow.Visibility = Visibility.Visible; // Поле имени полезно и при регистрации, и при Google-привязке
            _confirmPwdRow.Visibility = register ? Visibility.Visible : Visibility.Collapsed;
            _btnPrimarySubmit.Content = register ? "✨ Создать аккаунт и войти" : "🔐 Войти по паролю";
            _btnGoogleQuick.Content = register ? "G   Создать и войти через Google" : "G   Войти / Привязать через Google";

            _tabLoginBtn.Background = new SolidColorBrush(!register ? Color.FromRgb(0x25, 0x63, 0xEB) : Color.FromRgb(0x0B, 0x0F, 0x19));
            _tabLoginBtn.Foreground = new SolidColorBrush(!register ? Colors.White : Color.FromRgb(0x94, 0xA3, 0xB8));
            _tabLoginBtn.BorderBrush = new SolidColorBrush(!register ? Color.FromRgb(0x60, 0xA5, 0xFA) : Color.FromRgb(0x26, 0x33, 0x4D));

            _tabRegisterBtn.Background = new SolidColorBrush(register ? Color.FromRgb(0x10, 0xB9, 0x81) : Color.FromRgb(0x0B, 0x0F, 0x19));
            _tabRegisterBtn.Foreground = new SolidColorBrush(register ? Color.FromRgb(0x04, 0x21, 0x17) : Color.FromRgb(0x94, 0xA3, 0xB8));
            _tabRegisterBtn.BorderBrush = new SolidColorBrush(register ? Color.FromRgb(0x34, 0xD3, 0x99) : Color.FromRgb(0x26, 0x33, 0x4D));
        }

        private void RefreshSavedAccounts()
        {
            _savedAccountsHost.Children.Clear();
            var list = _authService.GetSavedAccounts();
            _savedAccountsHeader.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _savedAccountsHost.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            foreach (var acc in list.Take(4))
            {
                var row = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x19)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x33, 0x4D)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 7, 10, 7),
                    Margin = new Thickness(0, 0, 0, 5)
                };

                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var selectBtn = new Button
                {
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(0)
                };
                var infoStack = new StackPanel { Orientation = Orientation.Horizontal };
                var badge = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(14),
                    Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)),
                    Margin = new Thickness(0, 0, 9, 0),
                    Child = new TextBlock
                    {
                        Text = acc.AvatarInitials,
                        Foreground = Brushes.White,
                        FontWeight = FontWeights.Bold,
                        FontSize = 11,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                var textStack = new StackPanel();
                textStack.Children.Add(new TextBlock
                {
                    Text = $"{acc.DisplayName} ({acc.Provider})",
                    Foreground = Brushes.White,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold
                });
                textStack.Children.Add(new TextBlock
                {
                    Text = acc.RememberPassword ? $"{acc.Email} · пароль сохранён" : acc.Email,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    FontSize = 10.5
                });
                infoStack.Children.Add(badge);
                infoStack.Children.Add(textStack);
                selectBtn.Content = infoStack;
                selectBtn.Click += (_, _) =>
                {
                    try
                    {
                        _suppressEmailAutoFill = true;
                        _txtName.Text = acc.DisplayName;
                        _txtEmail.Text = acc.Email;
                        string? restoredPwd = _authService.TryGetRememberedPassword(acc.Email);
                        _pwdBox.Password = restoredPwd ?? "";
                        _chkRememberPassword.IsChecked = acc.RememberPassword;
                        if (acc.RememberPassword && string.IsNullOrEmpty(restoredPwd))
                        {
                            ShowNotice("Введите пароль один раз (или нажмите «Войти / Привязать через Google»), чтобы обновить его защищённое сохранение.");
                        }
                        else
                        {
                            _txtError.Visibility = Visibility.Collapsed;
                        }
                    }
                    catch (Exception ex)
                    {
                        ShowError($"Не удалось подставить профиль: {ex.Message}");
                    }
                    finally
                    {
                        _suppressEmailAutoFill = false;
                    }
                };
                HumanTooltipService.Attach(selectBtn, $"Подставить профиль «{acc.DisplayName}»", "Нажмите на карточку, чтобы сразу заполнить почту и сохранённый пароль для быстрого входа.");

                var delBtn = new Button
                {
                    Content = "✕",
                    Width = 26,
                    Height = 26,
                    Background = new SolidColorBrush(Color.FromRgb(0x29, 0x15, 0x1B)),
                    Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5)),
                    BorderThickness = new Thickness(0),
                    FontWeight = FontWeights.Bold
                };
                delBtn.Click += (_, _) =>
                {
                    _authService.DeleteSavedAccount(acc.Email);
                    RefreshSavedAccounts();
                };
                HumanTooltipService.Attach(delBtn, "Удалить сохранённый логин", "Убирает этот аккаунт из списка быстрого входа на этом ПК.");
                Grid.SetColumn(delBtn, 1);

                g.Children.Add(selectBtn);
                g.Children.Add(delBtn);
                row.Child = g;
                _savedAccountsHost.Children.Add(row);
            }
        }

        private void TxtEmail_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressEmailAutoFill) return;
            try
            {
                string email = _txtEmail.Text.Trim();
                if (!email.Contains('@')) return;
                string? restored = _authService.TryGetRememberedPassword(email);
                if (!string.IsNullOrEmpty(restored) && string.IsNullOrEmpty(_pwdBox.Password))
                {
                    _pwdBox.Password = restored;
                    _chkRememberPassword.IsChecked = true;
                }
            }
            catch { }
        }

        private void BtnPrimarySubmit_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                bool remMe = _chkRememberMe.IsChecked == true;
                bool remPwd = _chkRememberPassword.IsChecked == true;

                AuthActionResult res;
                if (_isRegisterMode)
                {
                    if (_pwdBox.Password != _pwdConfirmBox.Password)
                    {
                        ShowError("Пароли не совпадают.");
                        return;
                    }
                    res = _authService.RegisterAccount(_txtName.Text, _txtEmail.Text, _pwdBox.Password, remMe, remPwd, "BoostLab");
                }
                else
                {
                    res = _authService.SignInWithPassword(_txtEmail.Text, _pwdBox.Password, remMe, remPwd);
                }

                if (!res.Success || res.Account == null)
                {
                    ShowError(res.ErrorMessage);
                    return;
                }

                SignedInAccount = res.Account;
                DialogResult = true;
            }
            catch (Exception ex)
            {
                ShowError($"Ошибка входа: {ex.Message}");
            }
        }

        private void BtnGoogleQuick_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                bool remMe = _chkRememberMe.IsChecked == true;
                bool remPwd = _chkRememberPassword.IsChecked == true;
                string? pwd = string.IsNullOrEmpty(_pwdBox.Password) ? null : _pwdBox.Password;

                var res = _authService.SignInOrLinkGoogle(_txtName.Text, _txtEmail.Text, pwd, remMe, remPwd);
                if (!res.Success || res.Account == null)
                {
                    ShowError(res.ErrorMessage);
                    return;
                }

                SignedInAccount = res.Account;
                DialogResult = true;
            }
            catch (Exception ex)
            {
                ShowError($"Ошибка входа через Google: {ex.Message}");
            }
        }

        private void ShowError(string msg)
        {
            _txtError.Foreground = new SolidColorBrush(Color.FromRgb(0xFC, 0xA5, 0xA5));
            _txtError.Text = "⚠ " + msg;
            _txtError.Visibility = Visibility.Visible;
        }

        private void ShowNotice(string msg)
        {
            _txtError.Foreground = new SolidColorBrush(Color.FromRgb(0x93, 0xC5, 0xFD));
            _txtError.Text = "ℹ " + msg;
            _txtError.Visibility = Visibility.Visible;
        }

        private static TextBlock MakeFieldLabel(string text) => new()
        {
            Text = text,
            Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 4)
        };

        private static TextBox MakeTextBox(string tooltip) => new()
        {
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x19)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x39, 0x56)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 7, 10, 7),
            FontSize = 12,
            ToolTip = tooltip
        };

        private static PasswordBox MakePasswordBox() => new()
        {
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x19)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x39, 0x56)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 7, 10, 7),
            FontSize = 12
        };
    }
}
