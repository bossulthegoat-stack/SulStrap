using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SulStrap.Enums;
using SulStrap.UI.Elements.Base;

namespace SulStrap.UI.Elements.Dialogs;

public partial class CursorPreviewDialog : WpfUiWindow
{

    public SulStrap.Enums.CursorType? SelectedCursor { get; private set; }

    public CursorPreviewDialog()
    {
        InitializeComponent();
        LoadCursorPreviews();
        base.Closed += OnClosed;
    }

    private void LoadCursorPreviews()
    {
        SulStrap.Enums.CursorType[] array = new SulStrap.Enums.CursorType[9]
        {
            SulStrap.Enums.CursorType.Default,
            SulStrap.Enums.CursorType.FPSCursor,
            SulStrap.Enums.CursorType.CleanCursor,
            SulStrap.Enums.CursorType.DotCursor,
            SulStrap.Enums.CursorType.StoofsCursor,
            SulStrap.Enums.CursorType.From2006,
            SulStrap.Enums.CursorType.From2013,
            SulStrap.Enums.CursorType.WhiteDotCursor,
            SulStrap.Enums.CursorType.VerySmallWhiteDot
        };
        foreach (SulStrap.Enums.CursorType cursor in array)
        {
            FrameworkElement element = CreateCursorPreviewItem(cursor);
            CursorStackPanel.Children.Add(element);
        }
    }

    private Border CreateCursorPreviewItem(SulStrap.Enums.CursorType cursor)
    {
        Border border = new Border
        {
            BorderBrush = new SolidColorBrush(Colors.Gray),
            BorderThickness = new Thickness(1.0),
            Margin = new Thickness(5.0),
            Padding = new Thickness(10.0),
            Background = new SolidColorBrush(Colors.Transparent),
            Cursor = Cursors.Hand
        };
        border.Tag = cursor;
        StackPanel stackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };
        Image image = new Image
        {
            Width = 32.0,
            Height = 32.0,
            Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
        };
        try
        {
            string cursorImagePath = GetCursorImagePath(cursor);
            if (!string.IsNullOrEmpty(cursorImagePath))
            {
                Uri uriSource = new Uri("pack://application:,,,/Resources/Mods/" + cursorImagePath);
                image.Source = SulStrap.Utility.SafeImaging.FromUri(uriSource);
            }
        }
        catch
        {
            image.Source = null;
        }
        TextBlock element = new TextBlock
        {
            Text = GetCursorDisplayName(cursor),
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 14.0
        };
        stackPanel.Children.Add(image);
        stackPanel.Children.Add(element);
        border.Child = stackPanel;
        border.MouseLeftButtonUp += OnCursorClick;
        border.MouseEnter += OnCursorMouseEnter;
        border.MouseLeave += OnCursorMouseLeave;
        return border;
    }

    private void OnCursorClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border { Tag: SulStrap.Enums.CursorType cursor })
            return;
        SelectedCursor = cursor;
        base.DialogResult = true;
        Close();
    }

    private static void OnCursorMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is Border border)
            border.Background = new SolidColorBrush(Color.FromArgb(50, 100, 149, 237));
    }

    private static void OnCursorMouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is Border border)
            border.Background = new SolidColorBrush(Colors.Transparent);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        foreach (Border border in CursorStackPanel.Children.OfType<Border>())
        {
            border.MouseLeftButtonUp -= OnCursorClick;
            border.MouseEnter -= OnCursorMouseEnter;
            border.MouseLeave -= OnCursorMouseLeave;
        }
        base.Closed -= OnClosed;
    }

    private static string GetCursorImagePath(SulStrap.Enums.CursorType cursor)
    {
        return cursor switch
        {
            SulStrap.Enums.CursorType.FPSCursor => "Cursor/FPSCursor/ArrowCursor.png",
            SulStrap.Enums.CursorType.CleanCursor => "Cursor/CleanCursor/ArrowCursor.png",
            SulStrap.Enums.CursorType.DotCursor => "Cursor/DotCursor/ArrowCursor.png",
            SulStrap.Enums.CursorType.StoofsCursor => "Cursor/StoofsCursor/ArrowCursor.png",
            SulStrap.Enums.CursorType.From2006 => "Cursor/From2006/ArrowCursor.png",
            SulStrap.Enums.CursorType.From2013 => "Cursor/From2013/ArrowCursor.png",
            SulStrap.Enums.CursorType.WhiteDotCursor => "Cursor/WhiteDotCursor/ArrowCursor.png",
            SulStrap.Enums.CursorType.VerySmallWhiteDot => "Cursor/VerySmallWhiteDot/ArrowCursor.png",
            _ => string.Empty,
        };
    }

    private static string GetCursorDisplayName(SulStrap.Enums.CursorType cursor)
    {
        return cursor switch
        {
            SulStrap.Enums.CursorType.Default => "Default",
            SulStrap.Enums.CursorType.FPSCursor => "FPS Cursor (V1)",
            SulStrap.Enums.CursorType.CleanCursor => "Clean Cursor",
            SulStrap.Enums.CursorType.DotCursor => "Dot Cursor",
            SulStrap.Enums.CursorType.StoofsCursor => "Stoofs Cursor",
            SulStrap.Enums.CursorType.From2006 => "2006 Legacy Cursor",
            SulStrap.Enums.CursorType.From2013 => "2013 Legacy Cursor",
            SulStrap.Enums.CursorType.WhiteDotCursor => "White Dot Cursor",
            SulStrap.Enums.CursorType.VerySmallWhiteDot => "Very Small White Dot",
            _ => cursor.ToString(),
        };
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        base.DialogResult = false;
        Close();
    }
}
