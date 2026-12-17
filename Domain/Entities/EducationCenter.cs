namespace ILMTOP.Domain.Entities;

public sealed class EducationCenter
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string Landmark { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public double Rating { get; init; }
    public int Reviews { get; init; }
    public decimal MinPrice { get; init; }
    public int Discount { get; init; }
    public bool FreeTrial { get; init; }
    public bool Verified { get; init; }
    public string Category { get; init; } = string.Empty;
    public string Age { get; init; } = string.Empty;
    public int AgeMin { get; init; }
    public int AgeMax { get; init; }
    public string Image { get; init; } = string.Empty;
    public double Lat { get; init; }
    public double Lng { get; init; }
    public Guid? OwnerId { get; set; }
}
