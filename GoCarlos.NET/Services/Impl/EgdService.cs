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

using GoCarlos.NET.Models;
using GoCarlos.NET.Services.Api;
using Newtonsoft.Json;
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace GoCarlos.NET.Services.Impl;

public sealed class EgdService : IEgdService
{
    private readonly HttpClient _client;

    public EgdService()
    {
        SocketsHttpHandler socketsHandler = new()
        {
            PooledConnectionLifetime = TimeSpan.FromSeconds(90)
        };

        _client = new HttpClient(socketsHandler);
    }

    public async Task<EGD_Data?> SearchByPinAsync(string pin)
    {
        string json = await GetJsonAsync("https://www.europeangodatabase.eu/EGD/GetPlayerDataByPIN.php?pin="
            + Uri.EscapeDataString(pin));
        return JsonConvert.DeserializeObject<EGD_Data>(json);
    }

    public async Task<EGD_DataList?> SearchByDataAsync(string lastName, string firstName)
    {
        string json = await GetJsonAsync("https://www.europeangodatabase.eu/EGD/GetPlayerDataByData.php?lastname="
            + Uri.EscapeDataString(lastName) + "&name=" + Uri.EscapeDataString(firstName));
        return JsonConvert.DeserializeObject<EGD_DataList>(json);
    }

    private async Task<string> GetJsonAsync(string url)
    {
        using HttpResponseMessage response = await _client.GetAsync(url).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
