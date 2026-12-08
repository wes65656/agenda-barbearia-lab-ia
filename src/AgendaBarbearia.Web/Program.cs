using AgendaBarbearia.Infrastructure;
using AgendaBarbearia.Web.Commands;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddBarbeariaInfrastructure(builder.Configuration);

var app = builder.Build();

if (args.Length == 1 && string.Equals(args[0], "provision-barber", StringComparison.OrdinalIgnoreCase))
{
    Environment.ExitCode = await ProvisionBarberCommand.RunAsync(app.Services);
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
