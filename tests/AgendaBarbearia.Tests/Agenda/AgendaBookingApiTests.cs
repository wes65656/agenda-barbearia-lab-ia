using System.Net;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using AgendaBarbearia.Agenda;
using AgendaBarbearia.Catalogo.EntityConfigurations;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaBarbearia.Tests.Agenda;

public sealed class AgendaBookingApiTests
{
    [Fact]
    public async Task Customer_can_book_available_slot_and_contact_is_private()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var day = NextBookableDate();
        var availabilityPath = $"/api/agenda/availability?barberId={barber.Id}&serviceId={CatalogServiceConfiguration.HaircutId}&date={day:yyyy-MM-dd}";
        using var availabilityResponse = await host.Client.GetAsync(availabilityPath);
        Assert.Equal(HttpStatusCode.OK, availabilityResponse.StatusCode);
        using var availabilityJson = JsonDocument.Parse(await availabilityResponse.Content.ReadAsStringAsync());
        var firstStart = availabilityJson.RootElement.GetProperty("startsLocal").EnumerateArray().First().GetString()!;

        var token = await host.GetAntiforgeryRequestTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/agenda/bookings")
        {
            Content = JsonContent.Create(new
            {
                barberId = barber.Id,
                serviceId = CatalogServiceConfiguration.HaircutId,
                startLocal = firstStart,
                customerName = "Cliente Confidencial",
                whatsApp = "+55 (82) 99999-9999"
            })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var bookingResponse = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, bookingResponse.StatusCode);
        var responseBody = await bookingResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Cliente Confidencial", responseBody, StringComparison.Ordinal);
        Assert.DoesNotContain("82999999999", responseBody, StringComparison.Ordinal);

        var nextToken = await host.GetAntiforgeryRequestTokenAsync();
        using var secondRequest = new HttpRequestMessage(HttpMethod.Post, "/api/agenda/bookings")
        {
            Content = JsonContent.Create(new
            {
                barberId = barber.Id,
                serviceId = CatalogServiceConfiguration.HaircutId,
                startLocal = firstStart,
                customerName = "Outra pessoa",
                whatsApp = "82988887777"
            })
        };
        secondRequest.Headers.Add("X-CSRF-TOKEN", nextToken);
        using var conflictResponse = await host.Client.SendAsync(secondRequest);
        Assert.Equal(HttpStatusCode.Conflict, conflictResponse.StatusCode);

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var occupancy = await context.AgendaOccupancies.Include(item => item.Contact).SingleAsync();
        Assert.Equal("Cliente Confidencial", occupancy.Contact!.CustomerName);
        Assert.Equal("5582999999999", occupancy.Contact.WhatsApp);
        Assert.Equal(TimeSpan.Zero, occupancy.StartUtc.Offset);
    }

    [Fact]
    public async Task Barber_sees_only_own_agenda_and_cannot_cancel_another_barbers_booking()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barberA = await host.CreateAccountAsync("Barber A", $"a-{Guid.NewGuid():N}@example.test", "Barber");
        var barberB = await host.CreateAccountAsync("Barber B", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var day = NextBookableDate();
        var localStart = day.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Unspecified);
        var schedule = new BusinessSchedule(TimeProvider.System);
        var start = schedule.ToUtc(localStart);
        var booking = AgendaOccupancy.CreateBooking(barberB.Id, start, start.AddMinutes(30),
            CatalogServiceConfiguration.HaircutId, "Corte", 30, null, "Cliente", "82999999999");
        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.AgendaOccupancies.Add(booking);
            await context.SaveChangesAsync();
        }

        using var clientA = host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var clientB = host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await LoginAsync(clientA, barberA.Email!, "Barber!Pass2026");
        await LoginAsync(clientB, barberB.Email!, "Barber!Pass2026");
        using var agendaA = await clientA.GetAsync($"/api/agenda/me?date={day:yyyy-MM-dd}");
        using var agendaB = await clientB.GetAsync($"/api/agenda/me?date={day:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, agendaA.StatusCode);
        Assert.Equal(HttpStatusCode.OK, agendaB.StatusCode);
        using var jsonA = JsonDocument.Parse(await agendaA.Content.ReadAsStringAsync());
        using var jsonB = JsonDocument.Parse(await agendaB.Content.ReadAsStringAsync());
        Assert.Empty(jsonA.RootElement.EnumerateArray());
        Assert.Equal(1, jsonB.RootElement.GetArrayLength());

        var tokenA = await GetAntiforgeryTokenAsync(clientA);
        using var cancelForeign = new HttpRequestMessage(HttpMethod.Post, $"/api/agenda/me/bookings/{booking.Id}/cancel");
        cancelForeign.Headers.Add("X-CSRF-TOKEN", tokenA);
        using var foreignResponse = await clientA.SendAsync(cancelForeign);
        Assert.Equal(HttpStatusCode.NotFound, foreignResponse.StatusCode);

        var tokenB = await GetAntiforgeryTokenAsync(clientB);
        using var cancelOwn = new HttpRequestMessage(HttpMethod.Post, $"/api/agenda/me/bookings/{booking.Id}/cancel");
        cancelOwn.Headers.Add("X-CSRF-TOKEN", tokenB);
        using var ownResponse = await clientB.SendAsync(cancelOwn);
        Assert.Equal(HttpStatusCode.NoContent, ownResponse.StatusCode);
    }

    [Fact]
    public async Task Concurrent_bookings_for_same_whats_app_never_exceed_three_active_reservations()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var day = NextBookableDate();
        var starts = BusinessSchedule.CandidateStarts(day).Take(5).ToArray();
        var token = await host.GetAntiforgeryRequestTokenAsync();
        string[] phones = ["82999991111", "+55 82 99999-1111", "082999991111", "55 (82) 99999-1111", "82 99999 1111"];
        var requests = starts.Zip(phones, (local, phone) => SendBookingAsync(host.Client, token, barber.Id, local, phone));
        var responses = await Task.WhenAll(requests);
        try
        {
            Assert.Equal(3, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
            Assert.Equal(2, responses.Count(response => response.StatusCode == HttpStatusCode.TooManyRequests));
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(3, await context.AgendaOccupancies.CountAsync(item => item.Kind == OccupancyKind.Booking));
        Assert.All(await context.BookingContacts.Select(contact => contact.WhatsApp).ToListAsync(),
            phone => Assert.Equal("5582999991111", phone));
    }

    [Fact]
    public async Task Booking_rejects_a_dummy_phone()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var token = await host.GetAntiforgeryRequestTokenAsync();
        using var response = await SendBookingAsync(host.Client, token, barber.Id,
            BusinessSchedule.CandidateStarts(NextBookableDate()).First(), "0000000000");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Booking_quota_serializes_requests_from_two_app_hosts_in_postgres()
    {
        await using var host = await PostgresApiHost.StartAsync();
        await using var replica = host.Factory.WithWebHostBuilder(_ => { });
        using var otherClient = replica.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var barber = await host.CreateAccountAsync("Barber", "quota@example.test", "Barber");
        var starts = BusinessSchedule.CandidateStarts(NextBookableDate()).Take(4).ToArray();
        const string phone = "5582999991111";
        var firstToken = await host.GetAntiforgeryRequestTokenAsync();
        var otherToken = await GetAntiforgeryTokenAsync(otherClient);
        for (var i = 0; i < 2; i++)
        {
            using var seeded = await SendBookingAsync(host.Client, firstToken, barber.Id, starts[i], phone);
            Assert.Equal(HttpStatusCode.Created, seeded.StatusCode);
        }

        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended('agenda.booking.quota:' || {phone}, 0))");

        var first = SendBookingAsync(host.Client, firstToken, barber.Id, starts[2], phone);
        var second = SendBookingAsync(otherClient, otherToken, barber.Id, starts[3], "+55 (82) 99999-1111");
        var elapsed = Stopwatch.StartNew();
        var waiting = 0;
        while (!first.IsCompleted && !second.IsCompleted && elapsed.Elapsed < TimeSpan.FromSeconds(10))
        {
            waiting = await context.Database.SqlQueryRaw<int>("""
                SELECT count(DISTINCT pid)::int AS "Value"
                FROM pg_locks
                WHERE locktype = 'advisory' AND NOT granted
                  AND pg_backend_pid() = ANY(pg_blocking_pids(pid))
                """).SingleAsync();
            if (waiting == 2) break;
            await Task.Delay(50);
        }

        await transaction.CommitAsync();
        using var firstResponse = await first;
        using var secondResponse = await second;
        Assert.Equal(2, waiting);
        Assert.Equal(
            new[] { HttpStatusCode.Created, HttpStatusCode.TooManyRequests },
            new[] { firstResponse.StatusCode, secondResponse.StatusCode }.Order());
        var rejected = firstResponse.StatusCode == HttpStatusCode.TooManyRequests ? firstResponse : secondResponse;
        using var error = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
        Assert.Equal("booking_quota_exceeded", error.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Migration_normalizes_old_contacts_and_preserves_unrecognized_numbers()
    {
        await using var host = await PostgresApiHost.StartAsync("20261208124533_AddAgendaOccupancies");
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var start = new DateTimeOffset(2027, 1, 5, 12, 0, 0, TimeSpan.Zero);
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        string[] legacy = ["82999991111", "082999991111", "5582999991111", "0000000000"];
        for (var index = 0; index < legacy.Length; index++)
        {
            var from = start.AddMinutes(30 * index);
            context.AgendaOccupancies.Add(AgendaOccupancy.CreateBooking(
                barber.Id, from, from.AddMinutes(30), CatalogServiceConfiguration.HaircutId,
                "Corte", 30, null, "Cliente", legacy[index]));
        }
        await context.SaveChangesAsync();
        await PostgresApiHost.MigrateAsync(context);

        var contacts = await context.BookingContacts.AsNoTracking().Select(item => item.WhatsApp).ToListAsync();
        Assert.Equal(3, contacts.Count(phone => phone == "5582999991111"));
        Assert.Contains("0000000000", contacts);
    }

    [Fact]
    public async Task Barber_cannot_block_reserved_time_and_releasing_booking_and_block_reopens_slot()
    {
        await using var host = await PostgresApiHost.StartAsync();
        var barber = await host.CreateAccountAsync("Barber", $"b-{Guid.NewGuid():N}@example.test", "Barber");
        var day = NextBookableDate();
        var localStart = day.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Unspecified);
        var start = new BusinessSchedule(TimeProvider.System).ToUtc(localStart);
        var booking = AgendaOccupancy.CreateBooking(barber.Id, start, start.AddMinutes(30),
            CatalogServiceConfiguration.HaircutId, "Corte", 30, null, "Cliente", "82999992222");
        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.AgendaOccupancies.Add(booking);
            await context.SaveChangesAsync();
        }

        using var client = host.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await LoginAsync(client, barber.Email!, "Barber!Pass2026");
        var token = await GetAntiforgeryTokenAsync(client);
        var blockBody = new { startLocal = localStart.ToString("yyyy-MM-dd'T'HH:mm"), endLocal = localStart.AddMinutes(30).ToString("yyyy-MM-dd'T'HH:mm") };
        using var overlappingBlock = new HttpRequestMessage(HttpMethod.Post, "/api/agenda/me/blocks") { Content = JsonContent.Create(blockBody) };
        overlappingBlock.Headers.Add("X-CSRF-TOKEN", token);
        using var conflict = await client.SendAsync(overlappingBlock);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        using var cancel = new HttpRequestMessage(HttpMethod.Post, $"/api/agenda/me/bookings/{booking.Id}/cancel");
        cancel.Headers.Add("X-CSRF-TOKEN", token);
        using var cancelled = await client.SendAsync(cancel);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);

        var blockToken = await GetAntiforgeryTokenAsync(client);
        using var createBlock = new HttpRequestMessage(HttpMethod.Post, "/api/agenda/me/blocks") { Content = JsonContent.Create(blockBody) };
        createBlock.Headers.Add("X-CSRF-TOKEN", blockToken);
        using var created = await client.SendAsync(createBlock);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var blockJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var blockId = blockJson.RootElement.GetProperty("id").GetGuid();

        var deleteToken = await GetAntiforgeryTokenAsync(client);
        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/agenda/me/blocks/{blockId}");
        delete.Headers.Add("X-CSRF-TOKEN", deleteToken);
        using var deleted = await client.SendAsync(delete);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var availability = await client.GetAsync($"/api/agenda/availability?barberId={barber.Id}&serviceId={CatalogServiceConfiguration.HaircutId}&date={day:yyyy-MM-dd}");
        using var availableJson = JsonDocument.Parse(await availability.Content.ReadAsStringAsync());
        Assert.Contains(localStart.ToString("yyyy-MM-dd'T'HH:mm"), availableJson.RootElement.GetProperty("startsLocal").EnumerateArray().Select(value => value.GetString()));
    }

    private static DateOnly NextBookableDate()
    {
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById(BusinessSchedule.TimeZoneId)).DateTime);
        for (var offset = 1; offset <= 30; offset++)
        {
            var day = localToday.AddDays(offset);
            if (day.DayOfWeek is not (DayOfWeek.Sunday or DayOfWeek.Monday)) return day;
        }
        throw new InvalidOperationException("No business day found in horizon.");
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        var token = await GetAntiforgeryTokenAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email, password })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/antiforgery");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("requestToken").GetString()!;
    }

    private static async Task<HttpResponseMessage> SendBookingAsync(HttpClient client, string token, Guid barberId, DateTime start, string whatsApp)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/agenda/bookings")
        {
            Content = JsonContent.Create(new
            {
                barberId,
                serviceId = CatalogServiceConfiguration.HaircutId,
                startLocal = start.ToString("yyyy-MM-dd'T'HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                customerName = "Cliente",
                whatsApp
            })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request);
    }
}
