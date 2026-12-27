// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.UnitTests;

public sealed class ValueListTests
{
    [Fact]
    public void TwoListsWithTheSameElementsAreEqual()
    {
        ValueList<string> one = ["a", "b"];
        ValueList<string> other = ["a", "b"];

        Assert.NotSame(one, other);
        Assert.True(one.Equals(other));
        Assert.Equal(one.GetHashCode(), other.GetHashCode());
        Assert.False(one.Equals(["b", "a"]));
        Assert.False(one.Equals(["a"]));
        Assert.False(one.Equals(null));

        // The operator says the same as the method. For a class it would otherwise ask whether they are one object.
        Assert.True(one == other);
        Assert.False(one != other);
        Assert.False(one == ["a"]);
        Assert.False(one == null);
        Assert.True((ValueList<string>?)null == null);
    }

    [Fact]
    public void AChangeLeavesTheListItWasMadeTo()
    {
        ValueList<int> before = [1, 2, 3];

        Assert.Equal([1, 2, 3, 4], before.Add(4));
        Assert.Equal([1, 3], before.RemoveAll(item => item == 2));
        Assert.Equal([1, 20, 30], before.Map(item => item > 1 ? item * 10 : item));
        Assert.Equal([1, 2, 3], before);
    }

    [Fact]
    public void WhatChangesNothingGivesTheSameListBack()
    {
        ValueList<string> list = ["a", "b"];

        Assert.Same(list, list.Map(item => new string(item)));
        Assert.Same(list, list.RemoveAll(item => item == "c"));
        Assert.Same(list, list.AddRange([]));
        Assert.Same(list, list.ToValueList());
    }

    [Fact]
    public void ItDoesNotKeepTheArrayItWasMadeOf()
    {
        var source = new[] { 1, 2 };
        var list = ValueList.Create<int>(source);
        source[0] = 9;

        Assert.Equal([1, 2], list);
    }
}
