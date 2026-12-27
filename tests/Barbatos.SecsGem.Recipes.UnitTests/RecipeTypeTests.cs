// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>The types, without a link.</summary>
public sealed class RecipeTypeTests
{
    [Fact]
    public void Every_code_is_the_catalogues()
    {
        Same<RecipeAcknowledgement>("RMACK");
        Same<RecipeGrant>("RMGRNT");
        Same<RecipeNamespaceCommand>("RMNSCMD");
        Same<RecipeStatus>("RCPSTAT");
        Same<RecipeCommand>("RCPCMD");
        Same<RecipeSectionCode>("RCPSECCODE");
        Same<RecipeRemoval>("RCPDEL");
        Same<RecipeChange>("RMCHGSTAT");
        Same<LargeRecipeAcknowledgement>("ACKC15");

        // A name on the wrong number would pass above.
        Assert.Equal((5, 8, 9, 10, 11, 12, 13, 14, 15, 16), (
            (int)RecipeCommand.Delete,
            (int)RecipeCommand.Unprotect,
            (int)RecipeCommand.Protect,
            (int)RecipeCommand.Verify,
            (int)RecipeCommand.Link,
            (int)RecipeCommand.Unlink,
            (int)RecipeCommand.Certify,
            (int)RecipeCommand.Decertify,
            (int)RecipeCommand.Download,
            (int)RecipeCommand.Upload));
        Assert.Equal((0, 1, 2, 3, 4), (
            (int)RecipeAcknowledgement.Successful,
            (int)RecipeAcknowledgement.CannotPerform,
            (int)RecipeAcknowledgement.PerformedWithErrors,
            (int)RecipeAcknowledgement.WillBePerformed,
            (int)RecipeAcknowledgement.NoSuchRequest));
        Assert.Equal((0, 1, 2, 3), ((int)RecipeGrant.Granted, (int)RecipeGrant.NotNow, (int)RecipeGrant.NoSpace, (int)RecipeGrant.OnHold));
        Assert.Equal((1, 5), ((int)RecipeNamespaceCommand.Create, (int)RecipeNamespaceCommand.Delete));
        Assert.Equal((1, 3, 4, 7, 8, 11), (
            (int)RecipeSectionCode.Generic,
            (int)RecipeSectionCode.GenericAndBody,
            (int)RecipeSectionCode.EveryAgent,
            (int)RecipeSectionCode.All,
            (int)RecipeSectionCode.OneAgent,
            (int)RecipeSectionCode.GenericBodyAndOneAgent));
        Assert.Equal((0, 1, 2, 3, 4), (
            (int)LargeRecipeAcknowledgement.Accepted,
            (int)LargeRecipeAcknowledgement.WillBePerformed,
            (int)LargeRecipeAcknowledgement.NotFound,
            (int)LargeRecipeAcknowledgement.PermissionNotGranted,
            (int)LargeRecipeAcknowledgement.Unspecified));
        Assert.Equal((1, 2, 3, 4, 5, 6, 7), (
            (int)RecipeChange.Created,
            (int)RecipeChange.Updated,
            (int)RecipeChange.Stored,
            (int)RecipeChange.Replaced,
            (int)RecipeChange.Deleted,
            (int)RecipeChange.Copied,
            (int)RecipeChange.Renamed));
        Assert.Equal((0, 8, 9), ((int)RecipeStatus.DoesNotExist, (int)RecipeStatus.Unprotected, (int)RecipeStatus.Protected));
        Assert.Equal((0, 1), ((int)RecipeRemoval.Delete, (int)RecipeRemoval.Deselect));
        Assert.Equal((8, 9, 15, 16), ((int)RecipeChange.Unprotected, (int)RecipeChange.Protected, (int)RecipeChange.Selected, (int)RecipeChange.Deselected));

        static void Same<T>(string item)
            where T : struct, Enum
        {
            Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));

            Assert.Equal(
                defined!.Codes.Select(static code => code.Value),
                Enum.GetValues<T>().Select(static code => Convert.ToUInt32(code, null).ToString()));
        }
    }

    [Fact]
    public void The_functions_that_are_answered_are_those_that_go_that_way()
    {
        (byte, byte)[] all = [.. RecipePeer.HandledMessages, .. RecipePeer.NamespaceMessages, .. RecipePeer.ExecutorMessages];

        Assert.Equal(all.Length, all.Distinct().Count());
        Assert.Equal(
            [1, 3, 5, 7, 9, 11, 13, 15, 17, 19, 21, 23, 25, 27, 29, 31, 33, 35, 49, 51, 53],
            all.Where(static one => one.Item1 == 15).Select(static one => (int)one.Item2).Order());

        foreach (var (stream, function) in all)
        {
            Assert.True(SecsCatalog.TryGetMessage(stream, function, out var row));
            Assert.Equal(RecipePeer.ExecutorMessages.Contains((stream, function)), row!.Direction is SecsMessageDirection.HostToEquipment);
        }
    }

    [Theory]
    [InlineData("ETCH-7", "ETCH-7")]
    [InlineData("ETCH-7  ", "ETCH-7")]
    [InlineData("PROD>ETCH-7>", "ETCH-7")]
    [InlineData("PROD>ETCH-7", "ETCH-7")]
    [InlineData("PROD>ETCH-7> ", "ETCH-7")]
    [InlineData("RecipeNamespace:PROD>Recipe:/etch/main;2>", "/etch/main;2")]
    [InlineData("HU:me:default", "HU:me:default")]
    [InlineData("PROD>>", "PROD>>")]
    [InlineData("", "")]
    public void A_recipes_identifier_is_the_last_object_of_its_specification(string specification, string id)
        => Assert.Equal(id, Make.Recipe(specification).Id);

    [Fact]
    public async Task A_body_is_bytes_or_text()
    {
        var token = TestContext.Current.CancellationToken;
        var text = RecipeBody.FromText("caf\u00E9");
        var bytes = RecipeBody.From("caf\u00E9"u8);

        Assert.Equal((4L, "4 character(s)", "caf\u00E9"), (text.Length, text.ToString(), text.GetText()));
        Assert.Equal((5L, "5 byte(s)", "caf\u00E9"), (bytes.Length, bytes.ToString(), bytes.GetText()));
        Assert.Throws<ArgumentException>("text", static () => RecipeBody.FromText("\u20AC"));
        Assert.Throws<ArgumentException>("destination", () => bytes.CopyTo(new byte[4]));

        var long1 = Make.Pattern(200_000);
        using var source = new MemoryStream(long1);
        using var target = new MemoryStream();
        var read = await RecipeBody.ReadFromAsync(source, token);
        await read.WriteToAsync(target, token);

        Assert.False(read.IsText);
        Assert.Equal(long1, target.ToArray());
        Assert.All(read.Chunks, static chunk => Assert.True(chunk.Length < 85_000));
        Assert.Equal("PROD>R (5 byte(s))", new Recipe { Specification = "PROD>R", Body = bytes }.ToString());
    }

    [Fact]
    public void A_value_is_a_copy_and_keeps_its_format()
    {
        RecipeAttribute attribute;
        RecipeParameter parameter;

        using (var item = SecsItem.L(SecsItem.U2(7), SecsItem.A("x")))
        using (var number = SecsItem.F8(1.5))
        {
            attribute = new RecipeAttribute("a", item);
            parameter = new RecipeParameter("p", number) { Rule = "r" };
        }

        for (var i = 0; i < 2; i++)
        {
            using var list = attribute.CreateValue();
            using var value = parameter.CreateValue();

            Assert.Equal((SecsFormat.U2, (ushort)7, "x"), (list[0].Format, list[0].FirstValue<ushort>(), list[1].GetString()));
            Assert.Equal((SecsFormat.F8, 1.5), (value.Format, value.FirstValue<double>()));
        }

        using var many = SecsItem.L();
        Assert.Throws<ArgumentException>("value", () => new RecipeParameter("p", many));
        Assert.Equal(("t", "u"), (new RecipeAttribute("a", "t").CreateValue().GetString(), new RecipeParameter("p", "u").CreateValue().GetString()));
    }

    [Fact]
    public void Null_arguments_throw()
    {
        using var item = SecsItem.U1(1);

        Assert.Throws<ArgumentNullException>("name", () => new RecipeAttribute(null!, item));
        Assert.Throws<ArgumentNullException>("value", static () => new RecipeAttribute("a", (SecsItem)null!));
        Assert.Throws<ArgumentNullException>("value", static () => new RecipeAttribute("a", (string)null!));
        Assert.Throws<ArgumentNullException>("name", () => new RecipeParameter(null!, item));
        Assert.Throws<ArgumentNullException>("value", static () => new RecipeParameter("a", (SecsItem)null!));
        Assert.Throws<ArgumentNullException>("value", static () => new RecipeParameter("a", (string)null!));
        Assert.Throws<ArgumentNullException>("text", static () => RecipeBody.FromText(null!));
        Assert.Throws<ArgumentNullException>("destination", static () => { _ = RecipeBody.Empty.WriteToAsync(null!, TestContext.Current.CancellationToken); });
        Assert.Throws<ArgumentNullException>("errors", static () => RecipeReply.Refused(null!));
        Assert.Throws<ArgumentNullException>("connection", static () => new RecipePeer(null!));
        Assert.Throws<ArgumentNullException>("notification", static () => new RecipeNotifiedEventArgs(null!));
        Assert.Throws<ArgumentNullException>("reply", static () => new RecipeVerifiedEventArgs("", "", null!));
        Assert.Throws<ArgumentNullException>("directory", static () => new RecipeStore(null!));
    }
}
