using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace BoxAverageTracker
{
    // Lays the panel's sections out in 1 to MaxColumns columns, in order,
    // choosing the number of columns that fits the window's shape best (the
    // window's Viewbox then scales it up as far as it goes): a tall window
    // gets one column, a short wide one a single row like a stream banner.
    // A section that starts a column drops its top divider.
    // ColumnWidth NaN (classic layout): a plain vertical stack.
    public class FlowColumns : Panel
    {
        public static readonly DependencyProperty ColumnWidthProperty = DependencyProperty.Register(
            "ColumnWidth", typeof(double), typeof(FlowColumns),
            new FrameworkPropertyMetadata(384.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
        public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
            "Gap", typeof(double), typeof(FlowColumns),
            new FrameworkPropertyMetadata(48.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
        public static readonly DependencyProperty MaxColumnsProperty = DependencyProperty.Register(
            "MaxColumns", typeof(int), typeof(FlowColumns),
            new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsMeasure));
        public static readonly DependencyProperty TargetSizeProperty = DependencyProperty.Register(
            "TargetSize", typeof(Size), typeof(FlowColumns),
            new FrameworkPropertyMetadata(new Size(440, 800), FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double ColumnWidth { get => (double)GetValue(ColumnWidthProperty); set => SetValue(ColumnWidthProperty, value); }
        public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }
        public int MaxColumns { get => (int)GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
        // The window's size: the shape to fill.
        public Size TargetSize { get => (Size)GetValue(TargetSizeProperty); set => SetValue(TargetSizeProperty, value); }

        public int Columns { get; private set; } = 1;

        private class Item { public UIElement El; public double H; public double Lead; public int Col; public double Y; }
        private List<Item> m_Items = new List<Item>();
        private Size m_Size;

        public FlowColumns() { ClipToBounds = true; }

        protected override Size MeasureOverride(Size available)
        {
            double cw = ColumnWidth;
            bool stack = double.IsNaN(cw);
            var items = new List<Item>();
            double widest = 0;
            foreach (UIElement el in InternalChildren)
            {
                el.Measure(new Size(stack ? available.Width : cw, double.PositiveInfinity));
                if (el.Visibility == Visibility.Collapsed || el.DesiredSize.Height < 0.5) continue;
                items.Add(new Item { El = el, H = el.DesiredSize.Height, Lead = LeadingSpace(el) });
                widest = Math.Max(widest, el.DesiredSize.Width);
            }
            m_Items = items;
            if (items.Count == 0) return m_Size = new Size(0, 0);

            if (stack)
            {
                double y = 0;
                foreach (var it in items) { it.Col = 0; it.Y = y; y += it.H; }
                Columns = 1;
                return m_Size = new Size(widest, y);
            }

            Thickness m = Margin;
            double tw = Math.Max(1, TargetSize.Width), th = Math.Max(1, TargetSize.Height);
            int bestN = 1; double bestScale = -1; List<int> bestStarts = null; double bestH = 0;
            for (int n = 1; n <= Math.Min(Math.Max(1, MaxColumns), items.Count); n++)
            {
                var starts = Partition(items, n, out double h);
                double w = n * cw + (n - 1) * Gap;
                double scale = Math.Min(tw / (w + m.Left + m.Right), th / (h + m.Top + m.Bottom));
                if (scale > bestScale * 1.03) { bestScale = scale; bestN = n; bestStarts = starts; bestH = h; }
            }

            Columns = bestN;
            int col = -1; double cy = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (bestStarts.Contains(i)) { col++; cy = -items[i].Lead; }
                items[i].Col = col; items[i].Y = cy; cy += items[i].H;
            }
            return m_Size = new Size(bestN * cw + (bestN - 1) * Gap, bestH);
        }

        protected override Size ArrangeOverride(Size final)
        {
            bool stack = double.IsNaN(ColumnWidth);
            double cw = stack ? final.Width : ColumnWidth;
            var shown = new HashSet<UIElement>(m_Items.Select(i => i.El));
            foreach (UIElement el in InternalChildren)
                if (!shown.Contains(el)) el.Arrange(new Rect(0, 0, 0, 0));
            foreach (var it in m_Items)
                it.El.Arrange(new Rect(it.Col * (cw + Gap), it.Y, cw, it.H));
            return final;
        }

        // Splits the sections, in order, into n columns with the shortest
        // tallest column. Returns the index each column starts at.
        private static List<int> Partition(List<Item> items, int n, out double height)
        {
            int k = items.Count;
            var best = new double[n + 1, k + 1];
            var from = new int[n + 1, k + 1];
            for (int c = 0; c <= n; c++) for (int i = 0; i <= k; i++) best[c, i] = double.PositiveInfinity;
            best[0, 0] = 0;
            for (int c = 1; c <= n; c++)
                for (int i = 1; i <= k; i++)
                    for (int j = c - 1; j < i; j++)
                    {
                        if (double.IsInfinity(best[c - 1, j])) continue;
                        double h = -items[j].Lead;
                        for (int x = j; x < i; x++) h += items[x].H;
                        double v = Math.Max(best[c - 1, j], h);
                        if (v < best[c, i]) { best[c, i] = v; from[c, i] = j; }
                    }
            height = best[n, k];
            var starts = new List<int>();
            for (int c = n, i = k; c > 0; i = from[c, i], c--) starts.Insert(0, from[c, i]);
            return starts;
        }

        // Space above a section's content that isn't needed at the top of a
        // column: its top divider (a 1-high Border) with its margins, or its
        // own top margin.
        private static double LeadingSpace(UIElement el)
        {
            double lead = 0;
            var e = el as FrameworkElement;
            while (e != null)
            {
                lead += e.Margin.Top;
                if (e is Border b && b.Child == null && b.Height == 1) return lead + 1 + b.Margin.Bottom;
                if (e is Panel p)
                {
                    e = p.Children.OfType<FrameworkElement>().FirstOrDefault(c => c.Visibility != Visibility.Collapsed);
                    continue;
                }
                if (e is Decorator d) { e = d.Child as FrameworkElement; continue; }
                break;
            }
            return (el as FrameworkElement)?.Margin.Top ?? 0;
        }
    }
}
