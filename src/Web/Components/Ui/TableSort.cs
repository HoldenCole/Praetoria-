using Microsoft.AspNetCore.Components;

namespace Praetoria.Web.Components.Ui;

/// <summary>
/// Sortable columns for a <see cref="DataTable"/> (docs/QOL_PLAYTEST.md 9: "sortable columns on the shared table part, everywhere it is
/// used"), the Houses table's way of doing it made one part: a head cell is clicked to sort by it, clicked again to turn the order round;
/// the column sorted by carries the brass underline (<c>th.sortable.here</c>) and a mark for the way it runs. One per table, kept by the
/// window that owns it:
/// <code>
/// private readonly TableSort _sort = new("price", desc: true);
/// &lt;th @attributes='_sort.Th(this, "price", "Sort by the price")'&gt;Price&lt;/th&gt;
/// @foreach (var g in _sort.Order(goods, (g, k) =&gt; k switch { "price" =&gt; g.Price, _ =&gt; g.Name }))
/// </code>
/// An empty key keeps the order the rows came in. Ties keep their order, so a sort is stable.
/// </summary>
public sealed class TableSort
{
    public TableSort(string key = "", bool desc = false) { Key = key; Desc = desc; }
    /// <summary>The column sorted by ("" for the rows' own order) and whether it runs from the most down.</summary>
    public string Key { get; private set; }
    public bool Desc { get; private set; }

    /// <summary>Sort by a column: the same one turns round; another starts the way it starts best (numbers from the most down, names
    /// from A).</summary>
    public void Toggle(string key, bool firstDesc)
    {
        if (Key == key) Desc = !Desc; else { Key = key; Desc = firstDesc; }
    }

    /// <summary>The attributes of a sortable head cell: its classes, the tip, the hooks for tools/browser (data-sort, and data-sorted with
    /// the way it runs on the column sorted by), and the click, which re-renders <paramref name="owner"/>.</summary>
    public Dictionary<string, object> Th(IHandleEvent owner, string key, string tip = "", string cls = "", bool firstDesc = true)
    {
        bool here = Key == key;
        var a = new Dictionary<string, object>
        {
            ["class"] = $"sortable{(cls.Length > 0 ? " " + cls : "")}{(here ? (Desc ? " here desc" : " here asc") : "")}",
            ["title"] = (tip.Length > 0 ? tip + " " : "") + (here ? (Desc ? "Sorted from the most down: click to turn it round." : "Sorted from the least up: click to turn it round.") : "Click to sort by it."),
            ["data-sort"] = key,
            ["aria-sort"] = here ? (Desc ? "descending" : "ascending") : "none",
            ["onclick"] = EventCallback.Factory.Create(owner, () => Toggle(key, firstDesc)),
        };
        if (here) a["data-sorted"] = Desc ? "desc" : "asc";
        return a;
    }

    /// <summary>The rows in the order chosen: <paramref name="by"/> gives each row's value for a column key (a number, a string, or null
    /// to put it last whichever way the column runs).</summary>
    public IEnumerable<T> Order<T>(IEnumerable<T> rows, Func<T, string, IComparable?> by)
    {
        if (Key.Length == 0) return rows;
        var keyed = rows.Select((r, i) => (r, i, k: by(r, Key))).ToList();
        int Cmp((T r, int i, IComparable? k) x, (T r, int i, IComparable? k) y)
        {
            if (x.k == null || y.k == null) return x.k == null && y.k == null ? x.i.CompareTo(y.i) : x.k == null ? 1 : -1;   // nothing known: last
            int c = x.k is string xs && y.k is string ys ? string.Compare(xs, ys, StringComparison.OrdinalIgnoreCase) : Comparer<object>.Default.Compare(x.k, y.k);
            if (Desc) c = -c;
            return c != 0 ? c : x.i.CompareTo(y.i);
        }
        keyed.Sort(Cmp);
        return keyed.Select(x => x.r);
    }
}
