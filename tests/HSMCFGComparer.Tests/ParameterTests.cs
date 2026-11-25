using HSMCFGComparer.Models;
using HSMCFGComparer.Services;
using HSMCFGComparer.ViewModels;

namespace HSMCFGComparer.Tests;

/// <summary>
/// Tests of the parameter dialog validation and of storing the parameters.
/// </summary>
public class ParameterTests
{
    [Theory]
    [InlineData("0,5", true)]
    [InlineData("0.5", true)]
    [InlineData("10", true)]
    [InlineData("10,5", false)]
    [InlineData("-1", false)]
    [InlineData("abc", false)]
    [InlineData("", false)]
    public void CostField_AcceptsNumbersFrom0To10(string text, bool valid)
    {
        var viewModel = new ParameterViewModel(new ComparerSettings(), "-O1");
        viewModel.Fields[0].Text = text;
        Assert.Equal(valid, viewModel.Fields[0].IsValid);
        Assert.Equal(valid, viewModel.ApplyCommand.CanExecute(null)); // "Übernehmen" disabled for invalid input
    }

    [Fact]
    public void ResetToDefaults_And_Apply_ReturnsEnteredValues()
    {
        var viewModel = new ParameterViewModel(new ComparerSettings { NodeInsertCost = 7 }, "-O1");
        Assert.Equal(7, viewModel.Fields[0].Value);

        viewModel.ResetToDefaultsCommand.Execute(null);
        viewModel.Fields[7].Text = "0,9";
        bool? closedWith = null;
        viewModel.CloseRequested += (_, applied) => closedWith = applied;
        viewModel.ApplyCommand.Execute(null);

        Assert.True(closedWith);
        Assert.Equal(2.0, viewModel.Result.NodeInsertCost);
        Assert.Equal(0.9, viewModel.Result.EqualThreshold, 6);
    }

    [Fact]
    public void SettingsService_SaveAndLoad_KeepsValues()
    {
        string path = Path.Combine(Path.GetTempPath(), "HSMCFGComparer.Tests", Guid.NewGuid() + ".json");
        var service = new SettingsService(path);
        Assert.Equal(2.0, service.Load().NodeInsertCost); // defaults without file

        service.Save(new ComparerSettings { NodeInsertCost = 5, EqualThreshold = 0.7 });
        ComparerSettings loaded = service.Load();

        Assert.Equal(5, loaded.NodeInsertCost);
        Assert.Equal(0.7, loaded.EqualThreshold, 6);
    }
}
