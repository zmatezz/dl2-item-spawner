using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DL2ItemSpawner
{
    public sealed class TourStep
    {
        public FrameworkElement Target { get; set; }
        public string TitleKey { get; set; }
        public string BodyKey { get; set; }
    }

    /// <summary>
    /// Market-standard spotlight onboarding overlay with dynamic cutout mask and anchored tooltip card.
    /// </summary>
    public sealed class TourOverlay : Grid
    {
        private readonly System.Windows.Shapes.Path _dimPath;
        private readonly Border _ring;
        private readonly Canvas _canvas;
        private readonly Border _tooltip;
        private readonly TextBlock _stepCounter;
        private readonly TextBlock _titleText;
        private readonly TextBlock _bodyText;
        private readonly Button _btnSkip;
        private readonly Button _btnBack;
        private readonly Button _btnNext;

        private readonly List<TourStep> _steps = new List<TourStep>();
        private int _index;
        private Action _onFinished;

        public TourOverlay(ResourceDictionary resources)
        {
            Visibility = Visibility.Collapsed;
            Background = Brushes.Transparent;

            _dimPath = new System.Windows.Shapes.Path
            {
                Fill = new SolidColorBrush(Color.FromArgb(165, 10, 11, 14)),
                IsHitTestVisible = true
            };
            Children.Add(_dimPath);

            _canvas = new Canvas { IsHitTestVisible = true };
            _ring = new Border
            {
                BorderBrush = Theme.Accent,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(6),
                IsHitTestVisible = false
            };
            _canvas.Children.Add(_ring);

            _tooltip = new Border
            {
                Width = 300,
                Background = Theme.BgRail,
                BorderBrush = Theme.Divider,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 14, 16, 14)
            };

            var stack = new StackPanel();
            var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            _stepCounter = new TextBlock
            {
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Accent,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_stepCounter, Dock.Right);
            _titleText = new TextBlock
            {
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.TextPrimary,
                TextWrapping = TextWrapping.Wrap
            };
            topRow.Children.Add(_stepCounter);
            topRow.Children.Add(_titleText);
            stack.Children.Add(topRow);

            _bodyText = new TextBlock
            {
                FontSize = 12,
                Foreground = Theme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 17,
                Margin = new Thickness(0, 0, 0, 14)
            };
            stack.Children.Add(_bodyText);

            var btnRow = new DockPanel();
            _btnSkip = new Button
            {
                Style = (Style)resources["GhostButton"],
                Padding = new Thickness(6, 5, 6, 5),
                FontSize = 11.5
            };
            _btnSkip.Click += (s, e) => Close();
            DockPanel.SetDock(_btnSkip, Dock.Left);
            btnRow.Children.Add(_btnSkip);

            var navRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _btnBack = new Button
            {
                Style = (Style)resources["SecondaryButton"],
                Padding = new Thickness(12, 5, 12, 5),
                Margin = new Thickness(0, 0, 6, 0),
                FontSize = 11.5
            };
            _btnBack.Click += (s, e) => { if (_index > 0) { _index--; Render(); } };

            _btnNext = new Button
            {
                Style = (Style)resources["PrimaryButton"],
                Padding = new Thickness(14, 5, 14, 5),
                FontSize = 11.5
            };
            _btnNext.Click += (s, e) =>
            {
                if (_index < _steps.Count - 1) { _index++; Render(); }
                else Close();
            };

            navRight.Children.Add(_btnBack);
            navRight.Children.Add(_btnNext);
            btnRow.Children.Add(navRight);
            stack.Children.Add(btnRow);

            _tooltip.Child = stack;
            _canvas.Children.Add(_tooltip);
            Children.Add(_canvas);

            SizeChanged += (s, e) => { if (Visibility == Visibility.Visible) Render(); };
        }

        public void Start(IEnumerable<TourStep> steps, Action onFinished)
        {
            _steps.Clear();
            _steps.AddRange(steps);
            _onFinished = onFinished;
            _index = 0;
            if (_steps.Count == 0) return;

            Visibility = Visibility.Visible;
            UpdateLayout();
            Render();
        }

        public void Close()
        {
            Visibility = Visibility.Collapsed;
            if (_onFinished != null)
            {
                Action cb = _onFinished;
                _onFinished = null;
                cb();
            }
        }

        private void Render()
        {
            if (_steps.Count == 0 || _index < 0 || _index >= _steps.Count)
                return;

            double cw = ActualWidth;
            double ch = ActualHeight;
            if (cw <= 10 || ch <= 10) return;

            TourStep step = _steps[_index];
            _stepCounter.Text = string.Format("{0} / {1}", _index + 1, _steps.Count);
            _titleText.Text = Localization.T(step.TitleKey);
            _bodyText.Text = Localization.T(step.BodyKey);
            _btnSkip.Content = Localization.T("tour_skip");
            _btnBack.Content = Localization.T("tour_back");
            _btnBack.IsEnabled = _index > 0;
            _btnNext.Content = _index == _steps.Count - 1 ? Localization.T("tour_done") : Localization.T("tour_next");

            Rect hole = Rect.Empty;
            if (step.Target != null && step.Target.IsVisible && step.Target.ActualWidth > 0 && step.Target.ActualHeight > 0)
            {
                try
                {
                    Point p = step.Target.TranslatePoint(new Point(0, 0), this);
                    const double pad = 5;
                    hole = new Rect(
                        Math.Max(0, p.X - pad),
                        Math.Max(0, p.Y - pad),
                        Math.Min(cw, step.Target.ActualWidth + pad * 2),
                        Math.Min(ch, step.Target.ActualHeight + pad * 2));
                }
                catch { hole = Rect.Empty; }
            }

            var full = new RectangleGeometry(new Rect(0, 0, cw, ch));
            if (!hole.IsEmpty)
            {
                var cutout = new RectangleGeometry(hole, 6, 6);
                _dimPath.Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, cutout);
                _ring.Visibility = Visibility.Visible;
                _ring.Width = hole.Width;
                _ring.Height = hole.Height;
                Canvas.SetLeft(_ring, hole.X);
                Canvas.SetTop(_ring, hole.Y);
            }
            else
            {
                _dimPath.Data = full;
                _ring.Visibility = Visibility.Collapsed;
            }

            // Measure tooltip to position cleanly without clipping off-screen
            _tooltip.Measure(new Size(300, ch));
            double tw = _tooltip.DesiredSize.Width > 0 ? _tooltip.DesiredSize.Width : 300;
            double th = _tooltip.DesiredSize.Height > 0 ? _tooltip.DesiredSize.Height : 140;

            double tx = (cw - tw) / 2;
            double ty = (ch - th) / 2;
            const double gap = 12;

            if (!hole.IsEmpty)
            {
                if (hole.Bottom + gap + th <= ch - 10)
                {
                    tx = hole.X;
                    ty = hole.Bottom + gap;
                }
                else if (hole.Top - gap - th >= 10)
                {
                    tx = hole.X;
                    ty = hole.Top - gap - th;
                }
                else if (hole.Right + gap + tw <= cw - 10)
                {
                    tx = hole.Right + gap;
                    ty = hole.Y;
                }
                else if (hole.Left - gap - tw >= 10)
                {
                    tx = hole.Left - gap - tw;
                    ty = hole.Y;
                }
            }

            tx = Math.Max(12, Math.Min(cw - tw - 12, tx));
            ty = Math.Max(12, Math.Min(ch - th - 12, ty));
            Canvas.SetLeft(_tooltip, tx);
            Canvas.SetTop(_tooltip, ty);
        }
    }
}
