// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.UnitTests;

public sealed class IdTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("etch-01")]
    [InlineData("01")]
    [InlineData("com")]
    [InlineData("com10")]
    [InlineData("console")]
    public void AnIdentifierIsSmallLettersDigitsAndHyphens(string text)
    {
        Assert.True(Id<Endpoint>.TryParse(text, out var id));
        Assert.Equal(text, id.Value);
        Assert.Equal(new Id<Endpoint>(text), id);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("-a")]
    [InlineData("a-")]
    [InlineData("Etch")]
    [InlineData("a b")]
    [InlineData("a.b")]
    [InlineData("a_b")]
    [InlineData("máy")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("con")]
    [InlineData("nul")]
    [InlineData("com1")]
    [InlineData("lpt9")]
    public void WhatCannotBeTheNameOfAFileEverywhereIsNone(string? text)
    {
        Assert.False(Id<Endpoint>.TryParse(text, out var id));
        Assert.Equal(default, id);
        Assert.Throws<ArgumentException>(() => new Id<Endpoint>(text!));
    }

    [Fact]
    public void SixtyFourLettersAreTheMost()
    {
        Assert.True(Id<Link>.IsValid(new string('a', 64)));
        Assert.False(Id<Link>.IsValid(new string('a', 65)));
    }

    [Fact]
    public void TheOneThatNamesNothingIsNotAnIdentifier()
    {
        Assert.Equal(string.Empty, default(Id<Link>).Value);
        Assert.NotEqual(default, new Id<Link>("a"));
    }
}
