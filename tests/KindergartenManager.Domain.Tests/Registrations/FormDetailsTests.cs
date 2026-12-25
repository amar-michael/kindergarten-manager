using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Domain.Tests.Registrations;

public class FormDetailsTests
{
    private static readonly DateOnly Today = new(2026, 12, 25);

    private static FormDetails Valid() => new(
        new FormChild("נועם", "לוי", null, new DateOnly(2024, 11, 20), "אלרגיה לבוטנים") { PhotoConsent = true },
        [new FormParent("נועה", "לוי", "000000018", "050-0000003", "noa@example.com")])
    {
        Address = "רחוב הדוגמה 3, עיר לדוגמה",
    };

    private static string[] Fields(FormDetails d) => d.Problems(Today).Select(p => p.Field).ToArray();

    [Fact]
    public void Complete_details_have_no_problems() => Assert.Empty(Fields(Valid()));

    [Fact]
    public void The_first_parent_needs_an_id_number_and_a_phone()
    {
        var d = Valid() with { Parents = [new FormParent("נועה", "לוי", null, null, null)] };

        Assert.Equal(["parents[0].nationalId", "parents[0].phone"], Fields(d));
    }

    [Fact]
    public void The_address_and_the_photo_answer_are_needed()
    {
        var d = Valid() with { Address = " ", Child = Valid().Child with { PhotoConsent = null } };

        Assert.Equal(["child.photoConsent", "address"], Fields(d));
    }

    [Fact]
    public void A_person_allowed_to_pick_up_needs_a_name_and_a_good_phone()
    {
        var d = Valid() with { Pickups = [new FormPickup("סבתא רחל", "סבתא", "050-0000009"), new FormPickup("", null, "123")] };

        Assert.Equal(["pickups[1].name", "pickups[1].phone"], Fields(d));
    }

    [Fact]
    public void A_second_parent_needs_only_a_name()
    {
        var d = Valid() with { Parents = [Valid().Parents[0], new FormParent("יואב", "לוי", null, null, null)] };

        Assert.Empty(Fields(d));
    }

    [Fact]
    public void Wrong_values_are_found()
    {
        var d = Valid() with
        {
            Child = new FormChild("", "לוי", "123", Today.AddDays(1), null) { PhotoConsent = false },
            Parents = [new FormParent("נועה", "לוי", "000000018", "12345", "not-an-email")],
        };

        Assert.Equal(["child.firstName", "child.nationalId", "child.birthDate", "parents[0].phone", "parents[0].email"], Fields(d));
    }

    [Fact]
    public void A_hidden_id_number_means_keep_the_one_in_the_system()
    {
        var d = Valid() with { Child = Valid().Child with { NationalId = "•••••0174" } };

        Assert.Empty(Fields(d));
        Assert.True(FormDetails.IsHidden("•••••0174"));
    }

    [Theory]
    [InlineData("050-1234567", true)]
    [InlineData("03 1234567", true)]
    [InlineData("1234567890", false)]
    [InlineData("050-123", false)]
    public void Phone_numbers(string phone, bool valid) => Assert.Equal(valid, FormDetails.IsPhone(phone));
}
