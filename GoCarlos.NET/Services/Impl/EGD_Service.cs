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
using System.Net.Http;
using System.Threading.Tasks;

namespace GoCarlos.NET.Services.Impl;

public static class EGDService
{
    private static readonly HttpClient client;

    static EGDService()
    {
        var socketsHandler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromSeconds(90)
        };

        client = new HttpClient(socketsHandler);
    }

    public static Task<string> SearchByPinAsync(string pin)
    {
        string url = "https://www.europeangodatabase.eu/EGD/GetPlayerDataByPIN.php?pin="
            + Uri.EscapeDataString(pin);
        return GetJsonAsync(url);
    }

    public static Task<string> SearchByDataAsync(string lastName, string name)
    {
        string url = "https://www.europeangodatabase.eu/EGD/GetPlayerDataByData.php?lastname="
            + Uri.EscapeDataString(lastName)
            + "&name="
            + Uri.EscapeDataString(name);
        return GetJsonAsync(url);
    }

    private static async Task<string> GetJsonAsync(string url)
    {
        using HttpResponseMessage response = await client.GetAsync(url).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
