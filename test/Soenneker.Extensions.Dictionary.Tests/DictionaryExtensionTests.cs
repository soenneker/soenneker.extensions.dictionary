using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using Soenneker.Tests.Unit;

namespace Soenneker.Extensions.Dictionary.Tests;

public class DictionaryExtensionTests : UnitTest
{
    [Test]
    public void Scalar_conversion_accepts_valid_text_and_preserves_defaults_on_failure()
    {
        var values = new Dictionary<string, object> { ["Code"] = "256", ["Letter"] = "ab", ["Day"] = "1", ["Date"] = "invalid" };
        ConversionTarget target = values.ToObject<ConversionTarget>();
        target.Code.Should().Be(42);
        target.Letter.Should().Be('x');
        target.Day.Should().Be(System.DayOfWeek.Friday);
        target.Date.Should().Be(System.DateTime.UnixEpoch);

        values["Code"] = "255";
        values["Letter"] = "z";
        target = values.ToObject<ConversionTarget>();
        target.Code.Should().Be(255);
        target.Letter.Should().Be('z');
    }

    [Test]
    public void Conversion_failures_preserve_initialized_properties()
    {
        var values = new Dictionary<string, object> { ["Total"] = "oops", ["Enabled"] = "unknown", ["Count"] = "9223372036854775808" };
        var result = values.ToObject<ConversionTarget>();
        result.Total.Should().Be(1m);
        result.Enabled.Should().BeTrue();
        result.Count.Should().Be(5);
    }

    [Test]
    public void Cached_setters_support_null_and_propagate_the_original_exception()
    {
        var values = new Dictionary<string, object> { ["Count"] = null! };
        values.ToObject<ConversionTarget>().Count.Should().BeNull();

        values.Add("Rejected", 1);
        System.Action apply = () => values.ToObject<ConversionTarget>();
        apply.Should().ThrowExactly<System.InvalidOperationException>();
    }

    [Test]
    public void Dictionary_copy_and_lookup_preserve_overwrite_and_first_match_behavior()
    {
        var source = new Dictionary<int, string> { [1] = "new", [2] = "new" };
        var destination = new Dictionary<int, string> { [1] = "old" };
        destination.AddDictionary(source);
        destination.TryGetKeyFromValue("new", out int key).Should().BeTrue();
        key.Should().Be(1);
        destination[2].Should().Be("new");
    }

    [Test]
    public void Invalid_integer_strings_leave_the_property_unchanged()
    {
        var values = new Dictionary<string, object> { ["Age"] = "invalid", ["Score"] = "2147483648" };
        ToObjectTarget target = values.ToObject<ToObjectTarget>();
        target.Age.Should().Be(0);
        target.Score.Should().BeNull();
    }

    [Test]
    public void TryGetValueFromKey_should_get_value()
    {
        string value = Faker.Random.AlphaNumeric(5);
        string key = Faker.Random.AlphaNumeric(5);

        var dictionary = new Dictionary<string, string>
        {
            {Faker.Random.AlphaNumeric(5), Faker.Random.AlphaNumeric(5)},
            {key, value}
        };

        bool succeeded = dictionary.TryGetKeyFromValue(value, out string? result);

        succeeded.Should().BeTrue();

        result.Should().Be(key);
    }

    [Test]
    public void AddRange_should_add_items()
    {
        var dictionary = new Dictionary<string, ComplexObject>();

        var list = AutoFaker.Generate<List<ComplexObject>>();

        dictionary.AddRange(list, c => c.Name);

        ComplexObject firstItem = list.First();

        dictionary[firstItem.Name].Value.Should().Be(firstItem.Value);
        dictionary.Count.Should().Be(list.Count);
    }

    [Test]
    public void ToObject_should_set_properties()
    {
        var dictionary = new Dictionary<string, object>
        {
            {nameof(ToObjectTarget.Name), "Jane"},
            {nameof(ToObjectTarget.Age), "42"},
            {nameof(ToObjectTarget.Score), "37"}
        };

        ToObjectTarget result = dictionary.ToObject<ToObjectTarget>();

        result.Name.Should().Be("Jane");
        result.Age.Should().Be(42);
        result.Score.Should().Be(37);
    }

    private sealed class ToObjectTarget
    {
        public int? Score { get; set; }

        public string? Name { get; set; }

        public int Age { get; set; }
    }
}
