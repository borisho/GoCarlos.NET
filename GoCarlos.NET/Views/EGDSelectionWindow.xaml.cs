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

using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GoCarlos.NET;

public partial class EgdSelectionWindow : Window
{
    private EgdSelectionViewModel? _subscribedViewModel;

    public EgdSelectionWindow()
    {
        InitializeComponent();
    }

    public EgdSelectionWindow(EgdSelectionViewModel viewModel) : this()
    {
        DataContext = viewModel;
        _subscribedViewModel = viewModel;
        _subscribedViewModel.CloseRequested += OnCloseRequested;
    }

    private void OnCloseRequested(object? sender, EventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void ListViewItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListViewItem listViewItem)
        {
            if (DataContext is EgdSelectionViewModel viewModel)
            {
                EGD_Data? selectedItem = listViewItem.DataContext as EGD_Data;
                if (selectedItem is not null)
                {
                    bool wasAlreadySelected = ReferenceEquals(viewModel.SelectedItem, selectedItem);
                    viewModel.SelectedItem = selectedItem;

                    if (wasAlreadySelected)
                    {
                        viewModel.SelectPlayerCommand.Execute(null);
                    }

                    e.Handled = false;
                }
            }
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.CloseRequested -= OnCloseRequested;
            _subscribedViewModel = null;
        }

        base.OnClosed(e);
    }
}
