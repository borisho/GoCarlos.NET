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

using System;
using System.Threading.Tasks;

namespace GoCarlos.NET;

public sealed class ClosingHelper
{
    public bool CloseApproved { get; private set; }
    public bool CloseInProcess { get; private set; }
    public async Task<bool> RequestCloseAsync(Func<Task<bool>> canCloseAsync)
    {
        ArgumentNullException.ThrowIfNull(canCloseAsync);

        if (CloseApproved) return true;
        if (CloseInProcess) return false;

        CloseInProcess = true;

        try
        {
            bool approved = await canCloseAsync();
            if (approved)
            {
                CloseApproved = true;
                CloseInProcess = false;
            }
            else
            {
                Reset();
            }
            return approved;
        }
        catch
        {
            Reset();
            throw;
        }
    }

    public void Reset()
    {
        CloseApproved = false;
        CloseInProcess = false;
    }
}
