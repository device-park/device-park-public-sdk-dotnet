using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Testinium.DevicePark.Errors;
using Xunit;

namespace Testinium.DevicePark.Tests;

public sealed class Java117ParityTests
{
    [Fact]
    public async Task DeviceStreamTicketUrlPostsToTheDevicePathAndReturnsTheUrl()
    {
        var handler = StubHandler.Json("{\"url\":\"wss://stream.example/stream?ticket=one-time\"}");
        using var client = TestClient.Create(handler);

        var url = await client.Devices.StreamTicketUrlAsync("SERIAL 1");

        Assert.Equal(HttpMethod.Post, handler.ApiRequests[0].Method);
        Assert.Equal(
            "/management/api/v2/public/devices/SERIAL%201/stream-ticket",
            handler.ApiRequests[0].Uri.AbsolutePath);
        Assert.Null(handler.ApiRequests[0].Body);
        Assert.Equal("wss://stream.example/stream?ticket=one-time", url);
    }

    [Fact]
    public async Task DeviceStreamTicketUrlRejectsEmptySerialAndEmptyTicket()
    {
        var handler = StubHandler.Json("{\"url\":\"  \"}");
        using var client = TestClient.Create(handler);

        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Devices.StreamTicketUrlAsync(" "));
        Assert.Empty(handler.Requests);

        var error = await Assert.ThrowsAsync<DeviceParkException>(
            () => client.Devices.StreamTicketUrlAsync("SERIAL-1"));
        Assert.Equal("stream ticket URL is empty", error.Message);
    }

    [Fact]
    public async Task DownloadReturnsTheBodyAsAStreamWithOctetStreamAccept()
    {
        var payload = new byte[] { 0x50, 0x4B, 0x03, 0x04, 0xFF };
        var handler = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });
        using var client = TestClient.Create(handler);

        using (var stream = await client.Applications.DownloadAsync("file-key-1"))
        using (var copy = new MemoryStream())
        {
            await stream.CopyToAsync(copy);
            Assert.Equal(payload, copy.ToArray());
        }

        var request = handler.ApiRequests[0];
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/storage/api/v1/public/applications/file-key-1", request.Uri.AbsolutePath);
        Assert.Equal("application/octet-stream", request.Headers["Accept"]);
    }

    [Fact]
    public async Task DownloadRetriesOnceAfterUnauthorized()
    {
        var handler = new StubHandler((_, call) => call == 1
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1 }) });
        using var client = TestClient.Create(handler);

        using var stream = await client.Applications.DownloadAsync("file-key-1");

        Assert.Equal(1, stream.ReadByte());
        Assert.Equal(2, handler.ApiRequests.Count);
        Assert.Equal(2, handler.TokenRequestCount);
    }

    [Fact]
    public async Task DownloadSurfacesServiceErrorsAndRejectsEmptyFileKey()
    {
        var handler = new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("{\"message\":\"not found\"}", Encoding.UTF8, "application/json")
        });
        using var client = TestClient.Create(handler);

        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Applications.DownloadAsync(" "));
        Assert.Empty(handler.Requests);

        var error = await Assert.ThrowsAsync<DeviceParkHttpException>(
            () => client.Applications.DownloadAsync("missing"));
        Assert.Equal(404, error.Status);
    }

    [Fact]
    public async Task PoolSettingsReadsTheSettingsDocument()
    {
        var handler = StubHandler.Json("{\"reservationEnabled\":true}");
        using var client = TestClient.Create(handler);

        var settings = await client.Pools.SettingsAsync("pool-1");

        Assert.Equal(HttpMethod.Get, handler.ApiRequests[0].Method);
        Assert.Equal("/management/api/v1/public/pools/pool-1/settings", handler.ApiRequests[0].Uri.AbsolutePath);
        Assert.True(settings.ReservationEnabled);
    }

    [Fact]
    public async Task SetReservationEnabledPutsTheFlag()
    {
        var handler = StubHandler.Json("{\"reservationEnabled\":false}");
        using var client = TestClient.Create(handler);

        var settings = await client.Pools.SetReservationEnabledAsync("pool-1", false);

        var request = handler.ApiRequests[0];
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("/management/api/v1/public/pools/pool-1/settings", request.Uri.AbsolutePath);
        Assert.Equal("{\"reservationEnabled\":false}", request.Body);
        Assert.False(settings.ReservationEnabled);
    }

    [Fact]
    public async Task PoolSettingsRejectEmptyPoolIdAndToleratesAMissingField()
    {
        var handler = StubHandler.Json("{}");
        using var client = TestClient.Create(handler);

        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Pools.SettingsAsync(""));
        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Pools.SetReservationEnabledAsync(" ", true));
        Assert.Empty(handler.Requests);

        var settings = await client.Pools.SettingsAsync("pool-1");
        Assert.Null(settings.ReservationEnabled);
    }

    [Fact]
    public async Task PoolExposesReservationEnabled()
    {
        var handler = StubHandler.Json(
            "{\"size\":20,\"page\":0,\"totalPages\":1,\"totalElements\":2,\"data\":[" +
            "{\"id\":\"p1\",\"name\":\"A\",\"isDefault\":true,\"reservationEnabled\":true}," +
            "{\"id\":\"p2\",\"name\":\"B\",\"isDefault\":false}]}");
        using var client = TestClient.Create(handler);

        var page = await client.Pools.ListAsync();

        Assert.True(page.Data[0].ReservationEnabled);
        Assert.Null(page.Data[1].ReservationEnabled);
    }
}
