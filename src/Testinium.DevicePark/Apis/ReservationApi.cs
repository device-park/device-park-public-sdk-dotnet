using System;
using System.Threading;
using System.Threading.Tasks;
using Testinium.DevicePark.Errors;
using Testinium.DevicePark.Internal;
using Testinium.DevicePark.Models;

namespace Testinium.DevicePark.Apis;

// DP-PARITY:JAVA-ONLY  Node SDK'da reservation API'si henuz yok.
public sealed class ReservationApi
{
    private const string ReservationPath = "/allocation/api/v1/public/reservations";

    private readonly DeviceParkHttpClient _httpClient;

    internal ReservationApi(DeviceParkHttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<Reservation> CreateAsync(
        DeviceReservationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw new DeviceParkConfigException("request is required");
        }

        if (string.IsNullOrWhiteSpace(request.DeviceSerial))
        {
            throw new DeviceParkConfigException("deviceSerial cannot be empty");
        }

        if (request.StartsAt is null || request.EndsAt is null)
        {
            throw new DeviceParkConfigException("startsAt and endsAt are required");
        }

        var response = await _httpClient
            .PostAsync(ReservationPath, JsonMapper.ToJson(request), cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return JsonMapper.FromJson<Reservation>(response);
    }

    public async Task<PageDto<Reservation>> ListAsync(
        ReservationSearchRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var effective = request ?? new ReservationSearchRequest.Builder().Build();
        var response = await _httpClient
            .GetAsync(ReservationPath, Query.Pagination(effective.Sorting, effective.Filters), cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return JsonMapper.FromJson<PageDto<Reservation>>(response);
    }

    public async Task<PageDto<Reservation>> ListBySerialAsync(
        string deviceSerial,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceSerial))
        {
            throw new DeviceParkConfigException("deviceSerial cannot be empty");
        }

        return await ListAsync(
            new ReservationSearchRequest.Builder()
                .AddFilter(ReservationFilter.SERIAL, deviceSerial, SearchOperation.EQUAL)
                .Build(),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<PageDto<Reservation>> ListByCodeAsync(
        string reservationCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reservationCode))
        {
            throw new DeviceParkConfigException("reservationCode cannot be empty");
        }

        return await ListAsync(
            new ReservationSearchRequest.Builder()
                .AddFilter(ReservationFilter.RESERVATION_CODE, reservationCode, SearchOperation.EQUAL)
                .Build(),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task CancelAsync(string reservationCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reservationCode))
        {
            throw new DeviceParkConfigException("reservationCode cannot be empty");
        }

        await _httpClient
            .DeleteAsync(ReservationPath + "/" + Uri.EscapeDataString(reservationCode), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
}
