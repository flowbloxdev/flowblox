using System.Collections.ObjectModel;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.UICore.ViewModels.ProjectPanel;

namespace FlowBloxTest.ProjectPanel;

[STATestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public class ProjectPanelSearchTests
{
    [TestMethod]
    public void SearchMatchesValuesOncePerRowAndWrapsInCanvasOrderWithoutChangingSelection()
    {
        using var lower = new FlowBlockNodeViewModel(new FormatFlowBlock { Name = "JoinAlpha", FormatExpression = "join / JOIN" });
        using var upper = new FlowBlockNodeViewModel(new FormatFlowBlock { Name = "Plain", FormatExpression = "joined value" });
        lower.Y = 200;
        upper.Y = 20;
        lower.IsSelected = true;
        var search = new ProjectPanelSearchViewModel(new[] { lower, upper });
        search.Open();
        search.Query = "JOIN";

        Assert.AreEqual(3, search.ResultCount);
        Assert.AreSame(upper, search.Current!.Node);
        Assert.AreEqual("joined value", search.Current.Row.Value);
        search.PreviousCommand.Execute(null);
        Assert.AreEqual("join / JOIN", search.Current!.Row.Value);
        search.NextCommand.Execute(null);
        Assert.AreSame(upper, search.Current!.Node);
        Assert.IsTrue(lower.IsSelected);
        search.Close();
        Assert.IsTrue(lower.IsSelected);
        Assert.IsFalse(upper.IsSearchResult);
        Assert.IsTrue(lower.Rows.Concat(upper.Rows).All(row => row.SearchTerm.Length == 0 && !row.IsCurrentSearchResult));
    }

    [TestMethod]
    public void SearchExcludesLabelsTooltipsAndHiddenModelProperties()
    {
        using var node = new FlowBlockNodeViewModel(new FormatFlowBlock { Name = "Visible", FormatExpression = "ordinary" });
        node.Rows.Add(new FlowBlockRenderRowViewModel("property", "hidden needle", "shown", "tooltip needle"));
        var search = new ProjectPanelSearchViewModel(new[] { node });
        search.Open();
        search.Query = "needle";

        Assert.AreEqual(0, search.ResultCount);
        search.Query = "shown";
        Assert.AreEqual(1, search.ResultCount);
        search.Query = "   ";
        Assert.AreEqual(0, search.ResultCount);
        Assert.IsFalse(node.IsSearchResult);
    }

    [TestMethod]
    public void RefreshReplacesStaleResultsAndClearsHighlightsOnRemovedNodes()
    {
        using var node = new FlowBlockNodeViewModel(new FormatFlowBlock { Name = "Join", FormatExpression = "join" });
        var nodes = new ObservableCollection<FlowBlockNodeViewModel> { node };
        var search = new ProjectPanelSearchViewModel(nodes);
        search.Open();
        search.Query = "join";
        var oldRow = search.Current!.Row;
        node.Rows.Clear();
        node.Rows.Add(new FlowBlockRenderRowViewModel("property", "Name", "Rejoined"));
        search.Refresh();

        Assert.AreEqual(1, search.ResultCount);
        Assert.AreEqual("Rejoined", search.Current!.Row.Value);
        Assert.AreEqual(string.Empty, oldRow.SearchTerm);
        nodes.Clear();
        search.Refresh();
        Assert.AreEqual(0, search.ResultCount);
        Assert.IsNull(search.Current);
        Assert.IsFalse(node.IsSearchResult);
    }
}
