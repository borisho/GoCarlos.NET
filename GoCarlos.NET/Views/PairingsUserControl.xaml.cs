// Copyright (C) 2023 Boris Dovčík
// This file is part of GoCarlos.NET.
//
// GoCarlos.NET is free software: you can redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the
// Free Software Foundation, either version 3, or (at your option) any
// later version.
//
// GoCarlos.NET is distributed in the hope that it will be useful, but
// WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along
// with GoCarlos.NET. If not, see <https://www.gnu.org/licenses/>.

using GoCarlos.NET.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GoCarlos.NET.Views;

public partial class PairingsUserControl : UserControl
{
    public PairingsUserControl()
    {
        InitializeComponent();
    }

    private void DataGridCell_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            if (sender is DataGridCell dataGridCell)
            {
                viewModel.SelectedPairing = dataGridCell.DataContext as PairingViewModel;
                if (viewModel.EditPairingResultCommand.CanExecute(viewModel.SelectedPairing))
                {
                    viewModel.EditPairingResultCommand.Execute(viewModel.SelectedPairing);
                    e.Handled = true;
                }
            }
        }
    }

    private void Pairings_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DataGrid grid || DataContext is not MainViewModel viewModel) return;

        DataGridRow? row = e.OriginalSource is not DependencyObject source
            ? null : ItemsControl.ContainerFromElement(grid, source) as DataGridRow;

        if (row is null)
        {
            grid.UnselectAll();
            viewModel.SelectedPlayer = null;
        }
    }

    private void Pairings_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not DataGrid grid || DataContext is not MainViewModel viewModel) return;

        Point position = Mouse.GetPosition(grid);
        HitTestResult hitTest = VisualTreeHelper.HitTest(grid, position);
        DependencyObject? source = hitTest?.VisualHit;
        DataGridRow? row = source is null ? null : ItemsControl.ContainerFromElement(grid, source) as DataGridRow;

        if (row?.Item is PairingViewModel pairing)
        {
            grid.SelectedItem = pairing;
            viewModel.SelectedPairing = pairing;
            viewModel.EditSelectedPairingCommand.NotifyCanExecuteChanged();
            viewModel.DeleteSelectedPairingCommand.NotifyCanExecuteChanged();
        }
        else
        {
            grid.UnselectAll();
            viewModel.SelectedPairing = null;
            e.Handled = true;
        }
    }
}
