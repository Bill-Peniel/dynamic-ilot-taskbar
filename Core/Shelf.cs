namespace Ilot.Core;

// Files kept at hand in the island. Only their paths: the files stay where they are.
public class Shelf(List<string> paths)
{
    public const int Capacity = 10;

    public IReadOnlyList<string> Paths => paths;

    // New files come first; the oldest ones leave when it is full. Returns true when something changed.
    public bool Add(IEnumerable<string> added)
    {
        var before = paths.ToList();
        foreach (var path in added.Reverse())
        {
            Remove(path);
            paths.Insert(0, path);
        }
        if (paths.Count > Capacity) paths.RemoveRange(Capacity, paths.Count - Capacity);
        return !paths.SequenceEqual(before);
    }

    public bool Remove(string path) => paths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) > 0;

    public void Clear() => paths.Clear();
}
