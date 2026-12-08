using AgendaBarbearia.Catalogo;

namespace AgendaBarbearia.Tests.Catalogo;

public sealed class CatalogServiceTests
{
    [Fact]
    public void Create_TrimsNameAndDescriptionAndStartsActive()
    {
        var service = CatalogService.Create(new CatalogServiceDraft(" Corte ", "  Clássico  ", 30, null, 2));

        Assert.Equal("Corte", service.Name);
        Assert.Equal("Clássico", service.Description);
        Assert.Null(service.PriceInCents);
        Assert.True(service.IsActive);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-30)]
    [InlineData(45)]
    [InlineData(330)]
    [InlineData(960)]
    [InlineData(1440)]
    public void Create_RejectsInvalidDuration(int? durationMinutes)
    {
        var draft = new CatalogServiceDraft("Corte", null, durationMinutes ?? 0, null, 0);

        var exception = Assert.Throws<CatalogServiceValidationException>(() => CatalogService.Create(draft));

        Assert.Contains("durationMinutes", exception.Errors.Keys);
    }

    [Fact]
    public void Create_RejectsBlankOrTooLongName()
    {
        foreach (var name in new[] { "  ", new string('x', 101) })
        {
            var exception = Assert.Throws<CatalogServiceValidationException>(() =>
                CatalogService.Create(new CatalogServiceDraft(name, null, 30, null, 0)));

            Assert.Contains("name", exception.Errors.Keys);
        }
    }

    [Theory]
    [InlineData(-1)]
    public void Create_RejectsNegativePrice(int priceInCents)
    {
        var exception = Assert.Throws<CatalogServiceValidationException>(() =>
            CatalogService.Create(new CatalogServiceDraft("Corte", null, 30, priceInCents, 0)));

        Assert.Contains("priceInCents", exception.Errors.Keys);
    }

    [Fact]
    public void Create_AllowsExplicitZeroPrice()
    {
        var service = CatalogService.Create(new CatalogServiceDraft("Corte", null, 30, 0, 0));

        Assert.Equal(0, service.PriceInCents);
    }

    [Fact]
    public void Update_ChangesDetailsAndPreservesIdentity()
    {
        var service = CatalogService.Create(new CatalogServiceDraft("Corte", null, 30, null, 0));
        var id = service.Id;

        service.Update(new CatalogServiceDraft("Barba", "Aparada", 60, 2500, 1));

        Assert.Equal(id, service.Id);
        Assert.Equal("Barba", service.Name);
        Assert.Equal("Aparada", service.Description);
        Assert.Equal(60, service.DurationMinutes);
        Assert.Equal(2500, service.PriceInCents);
        Assert.Equal(1, service.DisplayOrder);
    }

    [Fact]
    public void DeactivateAndReactivate_PreserveTheRecord()
    {
        var service = CatalogService.Create(new CatalogServiceDraft("Corte", null, 30, null, 0));

        service.Deactivate();
        Assert.False(service.IsActive);

        service.Activate();
        Assert.True(service.IsActive);
    }
}
