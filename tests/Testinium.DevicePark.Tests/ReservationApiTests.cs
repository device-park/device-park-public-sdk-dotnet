using System;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using Testinium.DevicePark.Errors;
using Testinium.DevicePark.Models;
using Xunit;

namespace Testinium.DevicePark.Tests;

public sealed class ReservationApiTests
{
    private const string Path = "/allocation/api/v1/public/reservations";
    private const string Code = "3f2b6c1e-9a4d-4c55-8f0e-1d2c3b4a5e6f";

    private const string ReservationJson =
        "{\"reservationCode\":\"" + Code + "\",\"deviceSerial\":\"R58M123ABC\",\"clientId\":\"live-testing\"," +
        "\"devicePoolId\":\"pool-1\",\"startsAt\":\"2026-12-03T10:00:00Z\",\"endsAt\":\"2026-12-03T11:00:00Z\"," +
        "\"status\":\"SCHEDULED\",\"usage\":\"NOT_USED\",\"deviceReserved\":false," +
        "\"createdAt\":\"2026-12-01T09:00:00.123456Z\",\"updatedAt\":\"2026-12-01T09:00:00.123456Z\"}";

    private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private static string Page(params string[] reservations) =>
        "{\"size\":20,\"page\":0,\"totalPages\":" + (reservations.Length > 0 ? 1 : 0) +
        ",\"totalElements\":" + reservations.Length + ",\"data\":[" + string.Join(",", reservations) + "]}";

    [Fact]
    public async Task CreatePostsRequestAndParsesReservation()
    {
        var handler = StubHandler.Json(ReservationJson);
        using var client = TestClient.Create(handler);

        var reservation = await client.Reservations.CreateAsync(new DeviceReservationRequest.Builder()
            .DeviceSerial("R58M123ABC")
            .DevicePoolId("pool-1")
            .StartsAt(Start)
            .EndsAt(Start.AddHours(1))
            .Build());

        var request = handler.ApiRequests[0];
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(Path, request.Uri.AbsolutePath);
        Assert.Equal(
            "{\"deviceSerial\":\"R58M123ABC\",\"devicePoolId\":\"pool-1\"," +
            "\"startsAt\":\"2026-12-03T10:00:00Z\",\"endsAt\":\"2026-12-03T11:00:00Z\"}",
            request.Body);

        Assert.Equal(Code, reservation.ReservationCode);
        Assert.Equal("R58M123ABC", reservation.DeviceSerial);
        Assert.Equal("live-testing", reservation.ClientId);
        Assert.Equal("pool-1", reservation.DevicePoolId);
        Assert.Equal("2026-12-03T10:00:00Z", reservation.StartsAt);
        Assert.Equal("2026-12-03T11:00:00Z", reservation.EndsAt);
        Assert.Equal(ReservationStatus.SCHEDULED, reservation.Status);
        Assert.Equal(ReservationUsage.NOT_USED, reservation.Usage);
        Assert.False(reservation.DeviceReserved);
    }

    [Fact]
    public async Task CreateConvertsOffsetTimesToUtcAndLeavesOutPoolWhenNotSet()
    {
        var handler = StubHandler.Json(ReservationJson);
        using var client = TestClient.Create(handler);
        var istanbulStart = new DateTimeOffset(2026, 12, 3, 13, 0, 0, TimeSpan.FromHours(3));

        await client.Reservations.CreateAsync(new DeviceReservationRequest.Builder()
            .DeviceSerial("R58M123ABC")
            .StartsAt(istanbulStart)
            .EndsAt(istanbulStart.AddMinutes(30.5))
            .Build());

        var body = handler.ApiRequests[0].Body!;
        Assert.DoesNotContain("devicePoolId", body);
        Assert.Contains("\"startsAt\":\"2026-12-03T10:00:00Z\"", body);
        Assert.Contains("\"endsAt\":\"2026-12-03T10:30:30Z\"", body);
    }

    [Fact]
    public async Task CreateRejectsIncompleteRequestWithoutCallingServer()
    {
        var handler = StubHandler.Json(ReservationJson);
        using var client = TestClient.Create(handler);

        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.CreateAsync(null!));
        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.CreateAsync(
            new DeviceReservationRequest.Builder().DeviceSerial(" ").StartsAt(Start).EndsAt(Start.AddHours(1)).Build()));
        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.CreateAsync(
            new DeviceReservationRequest.Builder().DeviceSerial("R58M123ABC").StartsAt(Start).Build()));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ListSendsSortingAndFiltersAsQueryParameters()
    {
        var handler = StubHandler.Json(Page(ReservationJson));
        using var client = TestClient.Create(handler);

        var page = await client.Reservations.ListAsync(new ReservationSearchRequest.Builder()
            .Page(0)
            .Size(50)
            .AddFilter(ReservationFilter.SERIAL, "R58M123ABC", SearchOperation.EQUAL)
            .AddFilter(ReservationFilter.STATUS, ReservationStatus.SCHEDULED, SearchOperation.EQUAL)
            .Build());

        var request = handler.ApiRequests[0];
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            Path + "?sorting.page=0&sorting.size=50&sorting.sortBy=ID&sorting.direction=DESC" +
            "&filters%5B0%5D.key=SERIAL&filters%5B0%5D.value=R58M123ABC&filters%5B0%5D.operation=EQUAL" +
            "&filters%5B1%5D.key=STATUS&filters%5B1%5D.value=SCHEDULED&filters%5B1%5D.operation=EQUAL",
            request.Uri.PathAndQuery);
        Assert.Single(page.Data);
        Assert.Equal("R58M123ABC", page.Data[0].DeviceSerial);
    }

    [Fact]
    public async Task ListUsesDefaultSortingWhenRequestOmitted()
    {
        var handler = StubHandler.Json(Page());
        using var client = TestClient.Create(handler);

        var page = await client.Reservations.ListAsync();

        Assert.Equal(
            Path + "?sorting.page=0&sorting.size=20&sorting.sortBy=ID&sorting.direction=DESC",
            handler.ApiRequests[0].Uri.PathAndQuery);
        Assert.True(page.IsEmpty);
    }

    [Fact]
    public async Task ListSendsTimeFiltersAsIso8601Utc()
    {
        var handler = StubHandler.Json(Page());
        using var client = TestClient.Create(handler);

        await client.Reservations.ListAsync(new ReservationSearchRequest.Builder()
            .AddFilter(ReservationFilter.STARTS_AT, Start.AddHours(1), SearchOperation.LESS_THAN)
            .AddFilter(ReservationFilter.ENDS_AT, new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc), SearchOperation.GREATER_THAN)
            .Build());

        var query = HttpUtility.ParseQueryString(handler.ApiRequests[0].Uri.Query);
        Assert.Equal("STARTS_AT", query["filters[0].key"]);
        Assert.Equal("2026-12-03T11:00:00Z", query["filters[0].value"]);
        Assert.Equal("LESS_THAN", query["filters[0].operation"]);
        Assert.Equal("ENDS_AT", query["filters[1].key"]);
        Assert.Equal("2026-12-03T10:00:00Z", query["filters[1].value"]);
        Assert.Equal("GREATER_THAN", query["filters[1].operation"]);
    }

    [Fact]
    public async Task UnknownStatusAndUsageDoNotBreakDeserialization()
    {
        var json = ReservationJson
            .Replace("\"SCHEDULED\"", "\"EXPIRED\"")
            .Replace("\"NOT_USED\"", "\"PARTIALLY_USED\"");
        var handler = StubHandler.Json(Page(json));
        using var client = TestClient.Create(handler);

        var reservation = (await client.Reservations.ListAsync()).Data[0];

        Assert.Equal(ReservationStatus.UNKNOWN, reservation.Status);
        Assert.Equal(ReservationUsage.UNKNOWN, reservation.Usage);
    }

    [Fact]
    public async Task ListBySerialFiltersOnSerialWithDefaultPaging()
    {
        var handler = StubHandler.Json(Page(ReservationJson));
        using var client = TestClient.Create(handler);

        var page = await client.Reservations.ListBySerialAsync("R58M123ABC");

        Assert.Equal(
            Path + "?sorting.page=0&sorting.size=20&sorting.sortBy=ID&sorting.direction=DESC" +
            "&filters%5B0%5D.key=SERIAL&filters%5B0%5D.value=R58M123ABC&filters%5B0%5D.operation=EQUAL",
            handler.ApiRequests[0].Uri.PathAndQuery);
        Assert.Single(page.Data);
    }

    [Fact]
    public async Task ListByCodeFiltersOnReservationCode()
    {
        var handler = StubHandler.Json(Page(ReservationJson));
        using var client = TestClient.Create(handler);

        var page = await client.Reservations.ListByCodeAsync(Code);

        Assert.Equal(
            Path + "?sorting.page=0&sorting.size=20&sorting.sortBy=ID&sorting.direction=DESC" +
            "&filters%5B0%5D.key=RESERVATION_CODE&filters%5B0%5D.value=" + Code +
            "&filters%5B0%5D.operation=EQUAL",
            handler.ApiRequests[0].Uri.PathAndQuery);
        Assert.Equal(Code, page.Data[0].ReservationCode);
    }

    [Fact]
    public async Task CancelSendsDeleteWithReservationCode()
    {
        var handler = StubHandler.Json("");
        using var client = TestClient.Create(handler);

        await client.Reservations.CancelAsync(Code);

        Assert.Equal(HttpMethod.Delete, handler.ApiRequests[0].Method);
        Assert.Equal(Path + "/" + Code, handler.ApiRequests[0].Uri.AbsolutePath);
    }

    [Fact]
    public async Task BlankIdentifiersAreRejectedBeforeAnyRequest()
    {
        var handler = StubHandler.Json(Page());
        using var client = TestClient.Create(handler);

        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.ListBySerialAsync(null!));
        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.ListBySerialAsync(" "));
        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.ListByCodeAsync(null!));
        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.ListByCodeAsync(" "));
        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.CancelAsync(null!));
        await Assert.ThrowsAsync<DeviceParkConfigException>(() => client.Reservations.CancelAsync("  "));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task AllocationRequestCarriesReservationCodeOnlyWhenSet()
    {
        var handler = StubHandler.Json("{\"allocationId\":\"alloc-1\"}");
        using var client = TestClient.Create(handler);

        await client.Allocations.CreateAsync(new DeviceAllocationRequest.Builder()
            .Serial("R58M123ABC")
            .ReservationCode(Code)
            .Build());
        await client.Allocations.CreateAsync(new DeviceAllocationRequest.Builder()
            .Serial("R58M123ABC")
            .Build());

        Assert.Contains("\"reservationCode\":\"" + Code + "\"", handler.ApiRequests[0].Body);
        Assert.DoesNotContain("reservationCode", handler.ApiRequests[1].Body);
    }
}
