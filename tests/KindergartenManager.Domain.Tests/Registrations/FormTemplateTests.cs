using KindergartenManager.Domain.Registrations;

namespace KindergartenManager.Domain.Tests.Registrations;

public class FormTemplateTests
{
    [Fact]
    public void Fields_are_filled_with_the_childs_details()
    {
        var values = new Dictionary<string, string> { ["שם הילד"] = "נועם לוי", ["מחיר חודשי"] = "3,800 ₪" };

        string text = FormTemplate.Fill("הרישום של {{שם הילד}} במחיר {{ מחיר חודשי }} לחודש.", values);

        Assert.Equal("הרישום של נועם לוי במחיר 3,800 ₪ לחודש.", text);
    }

    [Fact]
    public void A_field_without_a_value_stays_visible()
    {
        string text = FormTemplate.Fill("טלפון: {{טלפון}}", new Dictionary<string, string> { ["טלפון"] = "" });

        Assert.Equal("טלפון: [טלפון]", text);
    }

    [Fact]
    public void Unknown_fields_are_found()
    {
        var unknown = FormTemplate.UnknownFields("{{שם הילד}} {{שם הילדד}} {{שם הילדד}} {{גיל}}");

        Assert.Equal(["שם הילדד", "גיל"], unknown);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Registered_only_with_deposit_and_signed_form(bool depositPaid, bool formSigned, bool complete) =>
        Assert.Equal(complete, Completion.IsComplete(depositPaid, formSigned));

    [Fact]
    public void A_missing_detail_becomes_a_line_to_fill_in_by_hand()
    {
        string text = FormTemplate.WithBlanks("הילד, ת\"ז [מספר זהות הילד], ראו [נספח א]");

        Assert.Equal($"הילד, ת\"ז {FormTemplate.Blank}, ראו [נספח א]", text);   // other brackets stay
    }
}
