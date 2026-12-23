using KindergartenManager.Domain.People;

namespace KindergartenManager.Domain.Tests.People;

public class NationalIdTests
{
    [Theory]
    [InlineData("000000018")]
    [InlineData("18")]          // leading zeros may be left out
    [InlineData(" 000000026 ")]
    public void Valid_numbers_are_accepted(string id) => Assert.True(NationalId.IsValid(id));

    [Theory]
    [InlineData("000000019")]   // wrong check digit
    [InlineData("1234567890")]  // too long
    [InlineData("00000001a")]
    [InlineData("")]
    [InlineData(null)]
    public void Invalid_numbers_are_rejected(string? id) => Assert.False(NationalId.IsValid(id));

    [Fact]
    public void Normalize_pads_to_nine_digits() => Assert.Equal("000000018", NationalId.Normalize("18"));

    [Fact]
    public void Normalize_rejects_an_invalid_number() =>
        Assert.Throws<ArgumentException>(() => NationalId.Normalize("19"));
}
