using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using DrawingSystemIcons = System.Drawing.SystemIcons;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.Brush;
using Point = System.Windows.Point;

namespace UmaruKeyPet;

public partial class MainWindow : Window, IDisposable
{
    private const double DesignWidth = 760;
    private const double DesignHeight = 600;
    private const double KeyWidth = 55;
    private const double KeyHeight = 43;
    private const double KeyGap = 7;
    private const double KeyboardTop = 438;
    private const double MouseMinLeft = 646;
    private const double MouseMaxLeft = 694;
    private const double MouseMinTop = 404;
    private const double MouseMaxTop = 504;

    private static readonly MediaBrush KeyBackground = FreezeBrush("#FFFFFF");
    private static readonly MediaBrush KeyBorder = FreezeBrush("#C5CFD8");
    private static readonly MediaBrush KeyForeground = FreezeBrush("#2D3944");
    private static readonly MediaBrush ActiveBackground = FreezeBrush("#FFC44D");
    private static readonly MediaBrush ActiveBorder = FreezeBrush("#D87921");
    private static readonly MediaBrush ActiveForeground = FreezeBrush("#512C19");

    private readonly Dictionary<char, Border> _keyCaps = [];
    private readonly Dictionary<char, long> _activeKeys = [];
    private readonly Dictionary<int, BitmapImage> _moodImages = [];
    private readonly DispatcherTimer _blinkTimer;
    private readonly DispatcherTimer _mouseIdleTimer;
    private readonly HashSet<uint> _heldOtherKeys = [];
    private readonly Random _random = new();
    private readonly GlobalKeyboardHook _keyboardHook;
    private readonly GlobalMouseHook _mouseHook;
    private readonly Forms.NotifyIcon _trayIcon;
    private readonly object _mouseSync = new();
    private Border _otherKeyCap = null!;
    private TextBlock _otherKeyLabel = null!;
    private long _pressSequence;
    private char? _leftHandKey;
    private char? _rightHandKey;
    private bool _isExiting;
    private bool _disposed;
    private bool _mouseUpdateScheduled;
    private bool _hasCursorPosition;
    private bool _isMouseActive;
    private bool _isDragging;
    private int _pendingMouseX;
    private int _pendingMouseY;
    private int _lastMouseX;
    private int _lastMouseY;
    private int _currentMood;
    private double _petMouseLeft = 671;
    private double _petMouseTop = 454;
    private double _scale = 0.25;

    public MainWindow()
    {
        InitializeComponent();
        LoadMoodImages();
        BuildKeyboard();

        _keyboardHook = new GlobalKeyboardHook();
        _keyboardHook.KeyChanged += OnGlobalKeyChanged;

        _mouseHook = new GlobalMouseHook();
        _mouseHook.MouseMoved += OnGlobalMouseMoved;

        _trayIcon = CreateTrayIcon();

        _blinkTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2.8)
        };
        _blinkTimer.Tick += OnBlinkTimerTick;
        _blinkTimer.Start();

        _mouseIdleTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _mouseIdleTimer.Tick += OnMouseIdleTimerTick;

        Closing += OnWindowClosing;
    }

    private void BuildKeyboard()
    {
        AddKeyboardRow("QWERTYUIOP", 0);
        AddKeyboardRow("ASDFGHJKL", 1);
        AddKeyboardRow("ZXCVBNM", 2);
        AddOtherKey();
    }

    private void LoadMoodImages()
    {
        for (int mood = 1; mood <= 4; mood++)
        {
            _moodImages[mood] = new BitmapImage(
                new Uri($"pack://application:,,,/UmaruKeyPet;component/Assets/UmaruCharacter/mood-{mood}.png", UriKind.Absolute));
        }

        SetMood(_random.Next(1, 5));
    }

    private void SetMood(int mood)
    {
        _currentMood = mood;
        MoodImage.Source = _moodImages[mood];
    }

    private void OnMoodClick(object sender, RoutedEventArgs e)
    {
        int nextMood = _random.Next(1, 5);
        if (nextMood == _currentMood)
        {
            nextMood = nextMood % 4 + 1;
        }

        SetMood(nextMood);
        AnimateCharacterTap();
    }

    private void AddOtherKey()
    {
        const double left = 548;
        const double top = 2 * (KeyHeight + KeyGap);
        const double width = 95;

        _otherKeyLabel = new TextBlock
        {
            Text = "其它",
            FontFamily = (System.Windows.Media.FontFamily)FindResource("UiFont"),
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = KeyForeground,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = System.Windows.VerticalAlignment.Center
        };

        _otherKeyCap = new Border
        {
            Width = width,
            Height = KeyHeight,
            CornerRadius = new CornerRadius(6),
            Background = KeyBackground,
            BorderBrush = KeyBorder,
            BorderThickness = new Thickness(1),
            Child = _otherKeyLabel,
            RenderTransform = new TranslateTransform(),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 3,
                ShadowDepth = 2,
                Opacity = 0.2,
                Color = MediaColor.FromRgb(54, 65, 75)
            }
        };

        Canvas.SetLeft(_otherKeyCap, left);
        Canvas.SetTop(_otherKeyCap, top);
        KeyboardCanvas.Children.Add(_otherKeyCap);
    }

    private void AddKeyboardRow(string letters, int row)
    {
        double rowWidth = letters.Length * KeyWidth + (letters.Length - 1) * KeyGap;
        double startX = (KeyboardCanvas.Width - rowWidth) / 2;
        double top = row * (KeyHeight + KeyGap);

        for (int index = 0; index < letters.Length; index++)
        {
            char letter = letters[index];
            double left = startX + index * (KeyWidth + KeyGap);
            var transform = new TranslateTransform();

            var label = new TextBlock
            {
                Text = letter.ToString(),
                FontFamily = (System.Windows.Media.FontFamily)FindResource("UiFont"),
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = KeyForeground,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = System.Windows.VerticalAlignment.Center
            };

            var keyCap = new Border
            {
                Width = KeyWidth,
                Height = KeyHeight,
                CornerRadius = new CornerRadius(6),
                Background = KeyBackground,
                BorderBrush = KeyBorder,
                BorderThickness = new Thickness(1),
                Child = label,
                RenderTransform = transform,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    BlurRadius = 3,
                    ShadowDepth = 2,
                    Opacity = 0.2,
                    Color = MediaColor.FromRgb(54, 65, 75)
                }
            };

            Canvas.SetLeft(keyCap, left);
            Canvas.SetTop(keyCap, top);
            KeyboardCanvas.Children.Add(keyCap);
            _keyCaps[letter] = keyCap;
        }
    }

    private Forms.NotifyIcon CreateTrayIcon()
    {
        var showItem = new Forms.ToolStripMenuItem("显示小埋", null, (_, _) => ShowFromTray());
        var topmostItem = new Forms.ToolStripMenuItem("始终置顶")
        {
            Checked = Topmost,
            CheckOnClick = true
        };
        topmostItem.CheckedChanged += (_, _) => Dispatcher.Invoke(() => SetTopmost(topmostItem.Checked));

        var exitItem = new Forms.ToolStripMenuItem("退出", null, (_, _) => Dispatcher.Invoke(ExitApplication));
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(showItem);
        menu.Items.Add(topmostItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        var icon = new Forms.NotifyIcon
        {
            Text = "小埋键盘桌面精灵",
            Icon = DrawingSystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };
        icon.DoubleClick += (_, _) => Dispatcher.Invoke(ShowFromTray);
        return icon;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionNearBottomRight();
        System.Drawing.Point cursor = Forms.Cursor.Position;
        _lastMouseX = cursor.X;
        _lastMouseY = cursor.Y;
        _hasCursorPosition = true;
        MoveRightHandToDeskEdge();
    }

    private void OnGlobalMouseMoved(object? sender, GlobalMouseMoveEventArgs e)
    {
        lock (_mouseSync)
        {
            _pendingMouseX = e.X;
            _pendingMouseY = e.Y;
            if (_mouseUpdateScheduled)
            {
                return;
            }

            _mouseUpdateScheduled = true;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Render, ProcessPendingMouseMove);
    }

    private void ProcessPendingMouseMove()
    {
        int mouseX;
        int mouseY;
        lock (_mouseSync)
        {
            mouseX = _pendingMouseX;
            mouseY = _pendingMouseY;
            _mouseUpdateScheduled = false;
        }

        if (_disposed)
        {
            return;
        }

        if (_isDragging)
        {
            _lastMouseX = mouseX;
            _lastMouseY = mouseY;
            _hasCursorPosition = true;
            return;
        }

        if (!_hasCursorPosition)
        {
            _lastMouseX = mouseX;
            _lastMouseY = mouseY;
            _hasCursorPosition = true;
            return;
        }

        int deltaX = mouseX - _lastMouseX;
        int deltaY = mouseY - _lastMouseY;
        _lastMouseX = mouseX;
        _lastMouseY = mouseY;

        if (deltaX == 0 && deltaY == 0)
        {
            return;
        }

        _petMouseLeft = Math.Clamp(_petMouseLeft + deltaX * 0.18, MouseMinLeft, MouseMaxLeft);
        _petMouseTop = Math.Clamp(_petMouseTop + deltaY * 0.18, MouseMinTop, MouseMaxTop);
        Canvas.SetLeft(MouseVisual, _petMouseLeft);
        Canvas.SetTop(MouseVisual, _petMouseTop);
        _isMouseActive = true;
        _mouseIdleTimer.Stop();
        _mouseIdleTimer.Start();
        MoveRightHandToMouse();
    }

    private void MoveRightHandToMouse()
    {
        bool hasRightHandKey = _activeKeys.Keys.Any(key => !IsLeftHandKey(key));
        if (_heldOtherKeys.Count > 0 || hasRightHandKey)
        {
            return;
        }

        Point mouseCenter = new(
            _petMouseLeft + MouseVisual.Width / 2,
            _petMouseTop + MouseVisual.Height / 2);
        AnimateHand(RightHand, RightArm, mouseCenter, false, TimeSpan.Zero);
    }

    private void OnMouseIdleTimerTick(object? sender, EventArgs e)
    {
        _mouseIdleTimer.Stop();
        _isMouseActive = false;
        if (_heldOtherKeys.Count == 0 && !_activeKeys.Keys.Any(key => !IsLeftHandKey(key)))
        {
            MoveRightHandToDeskEdge();
        }
    }

    private void MoveRightHandToDeskEdge()
    {
        AnimateHand(RightHand, RightArm, new Point(490, 350), false, TimeSpan.FromMilliseconds(55));
    }

    private void PositionNearBottomRight()
    {
        Rect workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left + 12, workArea.Right - Width - 24);
        Top = Math.Max(workArea.Top + 12, workArea.Bottom - Height - 18);
    }

    private void OnGlobalKeyChanged(object? sender, GlobalKeyEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (e.IsLetter)
            {
                HandleLetterKey(e.Letter, e.IsDown);
            }
            else
            {
                HandleOtherKey(e.VirtualKey, e.IsDown);
            }
        });
    }

    private void HandleOtherKey(uint virtualKey, bool isDown)
    {
        if (!isDown)
        {
            _heldOtherKeys.Remove(virtualKey);
            if (_heldOtherKeys.Count == 0)
            {
                _otherKeyLabel.Text = "其它";
                _otherKeyLabel.FontSize = 14;
                SetKeyVisual(_otherKeyCap, false);
                ReassignHand(false);
            }
            return;
        }

        if (!_heldOtherKeys.Add(virtualKey))
        {
            return;
        }

        _otherKeyLabel.Text = GetKeyDisplayName(virtualKey);
        _otherKeyLabel.FontSize = _otherKeyLabel.Text.Length > 5 ? 11 : 14;
        SetKeyVisual(_otherKeyCap, true);
        AnimateOtherKeyStrike();
    }

    private void AnimateOtherKeyStrike()
    {
        Point target = GetKeyCenter(_otherKeyCap);
        AnimateHand(RightHand, RightArm, target, true);

        var boardImpact = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(180), BeginTime = TimeSpan.FromMilliseconds(200) };
        boardImpact.KeyFrames.Add(new EasingDoubleKeyFrame(KeyboardTop, KeyTime.FromPercent(0)));
        boardImpact.KeyFrames.Add(new EasingDoubleKeyFrame(KeyboardTop + 5, KeyTime.FromPercent(0.35)));
        boardImpact.KeyFrames.Add(new EasingDoubleKeyFrame(KeyboardTop, KeyTime.FromPercent(1), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        KeyboardBase.BeginAnimation(Canvas.TopProperty, boardImpact);
    }

    private static string GetKeyDisplayName(uint virtualKey) => virtualKey switch
    {
        0x08 => "BACK",
        0x09 => "TAB",
        0x0D => "ENTER",
        0x10 or 0xA0 or 0xA1 => "SHIFT",
        0x11 or 0xA2 or 0xA3 => "CTRL",
        0x12 or 0xA4 or 0xA5 => "ALT",
        0x14 => "CAPS",
        0x1B => "ESC",
        0x20 => "SPACE",
        0x21 => "PG UP",
        0x22 => "PG DN",
        0x23 => "END",
        0x24 => "HOME",
        0x25 => "LEFT",
        0x26 => "UP",
        0x27 => "RIGHT",
        0x28 => "DOWN",
        0x2D => "INS",
        0x2E => "DEL",
        0x5B or 0x5C => "WIN",
        >= 0x30 and <= 0x39 => ((char)virtualKey).ToString(),
        >= 0x60 and <= 0x69 => $"NUM {virtualKey - 0x60}",
        >= 0x70 and <= 0x87 => $"F{virtualKey - 0x6F}",
        0xBA => ";",
        0xBB => "+",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => $"KEY {virtualKey:X2}"
    };

    private void HandleLetterKey(char letter, bool isDown)
    {
        if (!_keyCaps.TryGetValue(letter, out Border? keyCap))
        {
            return;
        }

        if (isDown)
        {
            bool isFirstDown = !_activeKeys.ContainsKey(letter);
            _activeKeys[letter] = ++_pressSequence;
            SetKeyVisual(keyCap, true);

            if (isFirstDown)
            {
                LastKeyText.Text = letter.ToString();
                KeyBubble.Opacity = 1;
                AnimateCharacterTap();
            }

            MoveAssignedHand(letter);
        }
        else
        {
            _activeKeys.Remove(letter);
            SetKeyVisual(keyCap, false);
            ReassignHand(IsLeftHandKey(letter));

            if (_activeKeys.Count == 0)
            {
                LastKeyText.Text = "…";
                KeyBubble.Opacity = 0.82;
            }
            else
            {
                LastKeyText.Text = _activeKeys.MaxBy(pair => pair.Value).Key.ToString();
            }
        }
    }

    private static void SetKeyVisual(Border keyCap, bool isActive)
    {
        keyCap.Background = isActive ? ActiveBackground : KeyBackground;
        keyCap.BorderBrush = isActive ? ActiveBorder : KeyBorder;
        if (keyCap.Child is TextBlock label)
        {
            label.Foreground = isActive ? ActiveForeground : KeyForeground;
        }

        if (keyCap.RenderTransform is TranslateTransform transform)
        {
            var animation = new DoubleAnimation
            {
                To = isActive ? 4 : 0,
                Duration = TimeSpan.FromMilliseconds(isActive ? 55 : 90),
                EasingFunction = new QuadraticEase
                {
                    EasingMode = isActive ? EasingMode.EaseIn : EasingMode.EaseOut
                }
            };
            transform.BeginAnimation(TranslateTransform.YProperty, animation);
        }
    }

    private void MoveAssignedHand(char letter)
    {
        bool useLeftHand = IsLeftHandKey(letter);
        if (useLeftHand)
        {
            _leftHandKey = letter;
            AnimateHand(LeftHand, LeftArm, GetKeyCenter(_keyCaps[letter]), true);
        }
        else
        {
            _rightHandKey = letter;
            if (_heldOtherKeys.Count == 0)
            {
                AnimateHand(RightHand, RightArm, GetKeyCenter(_keyCaps[letter]), true);
            }
        }
    }

    private void ReassignHand(bool leftHand)
    {
        char? nextKey = _activeKeys
            .Where(pair => IsLeftHandKey(pair.Key) == leftHand)
            .OrderByDescending(pair => pair.Value)
            .Select(pair => (char?)pair.Key)
            .FirstOrDefault();

        if (leftHand)
        {
            _leftHandKey = nextKey;
            AnimateHand(LeftHand, LeftArm, nextKey is char key ? GetKeyCenter(_keyCaps[key]) : new Point(270, 350), nextKey.HasValue);
        }
        else
        {
            _rightHandKey = nextKey;
            if (nextKey is char key)
            {
                AnimateHand(RightHand, RightArm, GetKeyCenter(_keyCaps[key]), true);
            }
            else
            {
                if (_isMouseActive)
                {
                    MoveRightHandToMouse();
                }
                else
                {
                    MoveRightHandToDeskEdge();
                }
            }
        }
    }

    private static bool IsLeftHandKey(char letter) => "QWERTASDFGZXCVB".Contains(letter);

    private Point GetKeyCenter(Border keyCap)
    {
        double width = keyCap.ActualWidth > 0 ? keyCap.ActualWidth : keyCap.Width;
        double height = keyCap.ActualHeight > 0 ? keyCap.ActualHeight : keyCap.Height;
        return keyCap.TranslatePoint(new Point(width / 2, height / 2), RootCanvas);
    }

    private static void AnimateHand(
        FrameworkElement hand,
        System.Windows.Shapes.Path arm,
        Point keyCenter,
        bool pressing,
        TimeSpan? durationOverride = null)
    {
        bool isLeftHand = hand.Name == "LeftHand";
        double localCuffX = isLeftHand ? hand.Width - 5 : 5;
        Point currentCuff = new(
            (double)hand.GetValue(Canvas.LeftProperty) + localCuffX,
            (double)hand.GetValue(Canvas.TopProperty) + hand.Height / 2);
        HandPose pose = GetHandPose(hand, keyCenter);
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        TimeSpan duration = durationOverride ?? TimeSpan.FromMilliseconds(pressing ? 95 : 150);

        if (duration == TimeSpan.Zero)
        {
            hand.BeginAnimation(Canvas.LeftProperty, null);
            hand.BeginAnimation(Canvas.TopProperty, null);
            Canvas.SetLeft(hand, pose.TopLeft.X);
            Canvas.SetTop(hand, pose.TopLeft.Y);
            if (hand.RenderTransform is RotateTransform directRotation)
            {
                directRotation.BeginAnimation(RotateTransform.AngleProperty, null);
                directRotation.Angle = pose.Angle;
            }

            SetArmPose(arm, isLeftHand, pose.Cuff);
            return;
        }

        hand.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(pose.TopLeft.X, duration) { EasingFunction = easing });
        hand.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(pose.TopLeft.Y, duration) { EasingFunction = easing });
        if (hand.RenderTransform is RotateTransform rotation)
        {
            rotation.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(pose.Angle, duration) { EasingFunction = easing });
        }

        AnimateArm(arm, isLeftHand, currentCuff, pose.Cuff, duration, easing);
    }

    private static HandPose GetHandPose(FrameworkElement hand, Point keyCenter)
    {
        bool isLeftHand = hand.Name == "LeftHand";
        Point shoulder = isLeftHand ? new Point(300, 315) : new Point(460, 315);
        double deltaX = keyCenter.X - shoulder.X;
        double deltaY = keyCenter.Y - shoulder.Y;
        double distance = Math.Max(1, Math.Sqrt(deltaX * deltaX + deltaY * deltaY));
        double unitX = deltaX / distance;
        double unitY = deltaY / distance;
        double fingerReach = hand.Width - 10;
        Point cuff = new(
            keyCenter.X - unitX * fingerReach,
            keyCenter.Y - unitY * fingerReach);
        double localCuffX = isLeftHand ? hand.Width - 5 : 5;
        Point topLeft = new(cuff.X - localCuffX, cuff.Y - hand.Height / 2);
        double directionAngle = Math.Atan2(deltaY, deltaX) * 180 / Math.PI;
        double rotationAngle = isLeftHand ? directionAngle - 180 : directionAngle;
        return new HandPose(topLeft, cuff, rotationAngle);
    }

    private static void AnimateArm(
        System.Windows.Shapes.Path arm,
        bool isLeftHand,
        Point currentCuff,
        Point targetCuff,
        TimeSpan duration,
        IEasingFunction easing)
    {
        Point shoulder = isLeftHand ? new Point(300, 315) : new Point(460, 315);
        (Point currentControl1, Point currentControl2) = GetArmControls(shoulder, currentCuff);
        (Point targetControl1, Point targetControl2) = GetArmControls(shoulder, targetCuff);
        var segment = new BezierSegment(currentControl1, currentControl2, currentCuff, true);
        var figure = new PathFigure(shoulder, [segment], false);
        arm.Data = new PathGeometry([figure]);

        segment.BeginAnimation(BezierSegment.Point1Property, new PointAnimation(targetControl1, duration) { EasingFunction = easing });
        segment.BeginAnimation(BezierSegment.Point2Property, new PointAnimation(targetControl2, duration) { EasingFunction = easing });
        segment.BeginAnimation(BezierSegment.Point3Property, new PointAnimation(targetCuff, duration) { EasingFunction = easing });
    }

    private static void SetArmPose(System.Windows.Shapes.Path arm, bool isLeftHand, Point cuff)
    {
        Point shoulder = isLeftHand ? new Point(300, 315) : new Point(460, 315);
        (Point control1, Point control2) = GetArmControls(shoulder, cuff);
        var segment = new BezierSegment(control1, control2, cuff, true);
        arm.Data = new PathGeometry([new PathFigure(shoulder, [segment], false)]);
    }

    private static (Point Control1, Point Control2) GetArmControls(Point shoulder, Point cuff)
    {
        double deltaY = cuff.Y - shoulder.Y;
        return (
            new Point(shoulder.X, shoulder.Y + deltaY * 0.42),
            new Point(cuff.X, cuff.Y - deltaY * 0.28));
    }

    private readonly record struct HandPose(Point TopLeft, Point Cuff, double Angle);

    private void AnimateCharacterTap()
    {
        var bob = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(180)
        };
        bob.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(0)));
        bob.KeyFrames.Add(new EasingDoubleKeyFrame(4, KeyTime.FromPercent(0.45), new QuadraticEase()));
        bob.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1), new QuadraticEase()));
        CharacterBob.BeginAnimation(TranslateTransform.YProperty, bob);

        var mouth = new ObjectAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(220)
        };
        mouth.KeyFrames.Add(new DiscreteObjectKeyFrame(
            Geometry.Parse("M 181,178 Q 190,192 199,178"),
            KeyTime.FromPercent(0)));
        mouth.KeyFrames.Add(new DiscreteObjectKeyFrame(
            Geometry.Parse("M 180,178 Q 190,187 200,178"),
            KeyTime.FromPercent(1)));
        MouthPath.BeginAnimation(System.Windows.Shapes.Path.DataProperty, mouth);
    }

    private void OnBlinkTimerTick(object? sender, EventArgs e)
    {
        _blinkTimer.Interval = TimeSpan.FromSeconds(2.5 + _random.NextDouble() * 3.2);

        var blink = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(180)
        };
        blink.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0)));
        blink.KeyFrames.Add(new EasingDoubleKeyFrame(0.12, KeyTime.FromPercent(0.45)));
        blink.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(1)));
        LeftEyeScale.BeginAnimation(ScaleTransform.ScaleYProperty, blink);
        RightEyeScale.BeginAnimation(ScaleTransform.ScaleYProperty, blink.Clone());
    }

    private void OnWindowMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || IsInsideButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        _mouseIdleTimer.Stop();
        _isMouseActive = false;
        _isDragging = true;
        try
        {
            DragMove();
        }
        finally
        {
            _isDragging = false;
            System.Drawing.Point cursor = Forms.Cursor.Position;
            _lastMouseX = cursor.X;
            _lastMouseY = cursor.Y;
            _hasCursorPosition = true;
            MoveRightHandToDeskEdge();
        }

        e.Handled = true;
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void OnPinClick(object sender, RoutedEventArgs e) => SetTopmost(!Topmost);

    private void OnTopmostMenuClick(object sender, RoutedEventArgs e) => SetTopmost(TopmostMenuItem.IsChecked);

    private void SetTopmost(bool value)
    {
        Topmost = value;
        TopmostMenuItem.IsChecked = value;
        PinButton.Opacity = value ? 1 : 0.45;
        PinButton.ToolTip = value ? "取消置顶" : "保持置顶";
    }

    private void OnScaleMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string value } &&
            double.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out double scale))
        {
            SetScale(scale);
        }
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        SetScale(_scale + (e.Delta > 0 ? 0.05 : -0.05));
        e.Handled = true;
    }

    private void SetScale(double value)
    {
        _scale = Math.Clamp(value, 0.25, 1.25);
        RootScale.ScaleX = _scale;
        RootScale.ScaleY = _scale;
        Width = DesignWidth * _scale;
        Height = DesignHeight * _scale;
    }

    private void OnHideClick(object sender, RoutedEventArgs e) => Hide();

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void OnExitClick(object sender, RoutedEventArgs e) => ExitApplication();

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        Close();
        System.Windows.Application.Current.Shutdown();
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_isExiting)
        {
            e.Cancel = true;
            Hide();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _blinkTimer.Stop();
        _mouseIdleTimer.Stop();
        _keyboardHook.KeyChanged -= OnGlobalKeyChanged;
        _keyboardHook.Dispose();
        _mouseHook.MouseMoved -= OnGlobalMouseMoved;
        _mouseHook.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
    }

    private static SolidColorBrush FreezeBrush(string hex)
    {
        var brush = new SolidColorBrush((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
