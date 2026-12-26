// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using static Barbatos.SecsGem.Objects.ObjectAttributeRelation;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>How a value sent stands to the attribute an object has, asked over the link.</summary>
public class ObjectRelationTests
{
    /// <summary>The value sent, the attribute there is, and which of the eight hold: <c>null</c> cannot be judged.</summary>
    public static TheoryData<string, string, string?> Pairs => new()
    {
        // Numbers are numbers whatever their formats are.
        { "U1 3", "U4 3", "= <= >=" },
        { "U1 3", "I2 4", "!= < <=" },
        { "I8 -1", "U8 18446744073709551615", "!= < <=" },
        { "F8 2.5", "U1 2", "!= > >=" },
        { "F4 2", "I4 2", "= <= >=" },
        { "B 3", "U1 3", "= <= >=" },

        // Past 2^53 a double holds both of these as one number.
        { "U8 9007199254740993", "U8 9007199254740992", "!= > >=" },

        // Text goes by its characters.
        { "A CAR-1", "A CAR-1", "= <= >=" },
        { "A CAR-1", "A CAR-2", "!= < <=" },
        { "A b", "A B", "!= > >=" },
        { "A ", "A x", "!= < <=" },

        // Of several numbers there is equal and there is not, and no order.
        { "U1 1 2", "U2 1 2", "=" },
        { "U1 1 2", "U2 1 3", "!=" },
        { "U1 1", "U1 1 2", "!= in" },
        { "U1 3", "U1 1 2", "!= out" },

        // A set is a list as well.
        { "A b", "L a b c", "in" },
        { "A d", "L a b c", "out" },
        { "U1 1", "L a b c", "out" },

        // A word and a number have no relation at all, and a flag has only one.
        { "A 3", "U1 3", null },
        { "T 1", "T 1", "=" },
        { "T 1", "T 0", "!=" },
        { "T 1", "U1 1", null },
        { "F8 NaN", "U1 1", "!=" },
    };

    private static SecsItem Item(string text)
    {
        var words = text.Split(' ', 2);
        var values = words[1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var culture = System.Globalization.CultureInfo.InvariantCulture;

        return words[0] switch
        {
            "U1" => SecsItem.U1([.. values.Select(value => byte.Parse(value, culture))]),
            "B" => SecsItem.B([.. values.Select(value => byte.Parse(value, culture))]),
            "U2" => SecsItem.U2([.. values.Select(value => ushort.Parse(value, culture))]),
            "U4" => SecsItem.U4([.. values.Select(value => uint.Parse(value, culture))]),
            "U8" => SecsItem.U8([.. values.Select(value => ulong.Parse(value, culture))]),
            "I2" => SecsItem.I2([.. values.Select(value => short.Parse(value, culture))]),
            "I4" => SecsItem.I4([.. values.Select(value => int.Parse(value, culture))]),
            "I8" => SecsItem.I8([.. values.Select(value => long.Parse(value, culture))]),
            "F4" => SecsItem.F4([.. values.Select(value => float.Parse(value, culture))]),
            "F8" => SecsItem.F8([.. values.Select(value => double.Parse(value, culture))]),
            "T" => SecsItem.Boolean(words[1] == "1"),
            "L" => SecsItem.L([.. values.Select(SecsItem.A)]),
            _ => SecsItem.A(words[1]),
        };
    }

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Pairs))]
    public async Task Each_relation_holds_does_not_hold_or_cannot_be_judged(string value, string attribute, string? holding)
    {
        var token = TestContext.Current.CancellationToken;
        var objects = new ObjectInMemoryProvider();
        ObjectName one = new("Thing", "1");
        objects.Add(one);
        objects.Set(one, "It", Item(attribute));

        await using var pair = ObjectPair.Start(objects);
        await pair.OpenAsync();

        List<string> held = [];
        List<string> judged = [];

        foreach (var (name, relation) in new (string, ObjectAttributeRelation)[]
        {
            ("=", ValueEquals), ("!=", ValueDiffers), ("<", ValueIsLess), ("<=", ValueIsLessOrEqual),
            (">", ValueIsGreater), (">=", ValueIsGreaterOrEqual), ("in", ValueIsInSet), ("out", ValueIsNotInSet),
        })
        {
            var reply = await pair.Asker.GetObjectIdsAsync("Thing", [new ObjectQualifier { Name = "It", Relation = relation, Value = Item(value) }], token);

            if (reply.Status.IsSuccessful)
            {
                judged.Add(name);
            }
            else
            {
                Assert.Equal(ServiceErrorCodes.InvalidAttributeValue, Assert.Single(reply.Status.Errors).Code);
            }

            if (reply.Names.Count > 0)
            {
                held.Add(name);
            }
        }

        // One number stands to one number as to a set of one, so where the row does not say, it is not asked.
        var asksOfSets = holding?.Contains("in", StringComparison.Ordinal) is true || holding?.Contains("out", StringComparison.Ordinal) is true;

        Assert.Equal(holding ?? string.Empty, string.Join(' ', held.Where(name => asksOfSets || name is not ("in" or "out"))));
        Assert.Equal(holding is null, judged.TrueForAll(static name => name is "in" or "out") && !asksOfSets);
    }
}
