using MediCareLocal.Domain.Search;

namespace MediCareLocal.UnitTests.Search;

public sealed class PinAreaTests
{
    [Theory]
    [InlineData("Example Nagar S.O", "Example Nagar")]
    [InlineData("Example Nagar B.O.", "Example Nagar")]
    [InlineData("Example Nagar HO", "Example Nagar")]
    [InlineData("  EXAMPLE   NAGAR  SO ", "Example Nagar")]
    [InlineData("Example G.P.O.", "Example G.P.O.")]
    [InlineData("Leso", "Leso")]
    public void FromPostOffice_NamesTheAreaWithoutTheKindOfOffice(string office, string area)
    {
        Assert.Equal(area, FromPostOffice(office: office)!.Key.Area);
    }

    [Theory]
    [InlineData("WEST BENGAL", "West Bengal")]
    [InlineData("JAMMU AND KASHMIR", "Jammu and Kashmir")]
    [InlineData("Tamil Nadu", "Tamil Nadu")]
    public void FromPostOffice_WritesCapitalsAsNames(string state, string expected)
    {
        Assert.Equal(expected, FromPostOffice(state: state)!.State);
    }

    [Theory]
    [InlineData("012345")]
    [InlineData("70001")]
    [InlineData("7000011")]
    [InlineData("70000A")]
    [InlineData("")]
    public void FromPostOffice_WithAWrongPinCode_IsRefused(string pinCode)
    {
        Assert.Null(FromPostOffice(pinCode: pinCode));
    }

    [Theory]
    [InlineData("NA")]
    [InlineData(" ")]
    public void FromPostOffice_WithoutAName_IsRefused(string name)
    {
        Assert.Null(FromPostOffice(office: name));
        Assert.Null(FromPostOffice(district: name));
        Assert.Null(FromPostOffice(state: name));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(88.35, 22.57)]
    [InlineData(51.5, -0.12)]
    [InlineData(double.NaN, 88.35)]
    public void Location_OutsideIndia_IsNoLocation(double latitude, double longitude)
    {
        Assert.Null(Location.InIndia(latitude, longitude));
    }

    private static PinArea? FromPostOffice(
        string pinCode = "700001", string office = "Example S.O", string district = "Example", string state = "Example") =>
        PinArea.FromPostOffice(pinCode, office, district, state, null);
}
