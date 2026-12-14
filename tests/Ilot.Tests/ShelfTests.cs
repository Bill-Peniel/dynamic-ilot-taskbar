using Ilot.Core;

namespace Ilot.Tests;

public class ShelfTests
{
    readonly List<string> _paths = [];
    readonly Shelf _shelf;

    public ShelfTests() => _shelf = new(_paths);

    [Fact]
    public void Newest_files_come_first_in_their_own_order()
    {
        _shelf.Add(["a"]);
        Assert.True(_shelf.Add(["b", "c"]));
        Assert.Equal(["b", "c", "a"], _paths);
    }

    [Fact]
    public void Same_file_is_kept_once_whatever_its_case()
    {
        _shelf.Add([@"C:\x.txt", @"C:\y.txt"]);
        _shelf.Add([@"c:\Y.TXT"]);
        Assert.Equal([@"c:\Y.TXT", @"C:\x.txt"], _paths);
        Assert.False(_shelf.Add([@"c:\Y.TXT"]));
    }

    [Fact]
    public void Oldest_files_leave_when_full()
    {
        _shelf.Add(Enumerable.Range(0, Shelf.Capacity).Select(i => $"old{i}"));
        _shelf.Add(["new"]);
        Assert.Equal(Shelf.Capacity, _paths.Count);
        Assert.Equal("new", _paths[0]);
        Assert.DoesNotContain($"old{Shelf.Capacity - 1}", _paths);
    }

    [Fact]
    public void Remove_tells_whether_it_was_there()
    {
        _shelf.Add(["a"]);
        Assert.True(_shelf.Remove("A"));
        Assert.False(_shelf.Remove("a"));
    }
}
