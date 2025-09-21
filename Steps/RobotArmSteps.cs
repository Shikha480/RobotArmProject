using NUnit.Framework;
using TechTalk.SpecFlow;
using RobotArmProject.Helpers;

namespace RobotArmProject.Steps;

[Binding]
public class RobotArmSteps : TestBase
{
    private string _input = string.Empty, _output = string.Empty, _results = string.Empty;
    private bool _pass;

  
    [Given(@"input file ""(.*)""")]
    public void Given_InputFilePathIsResolved(string input)
    {
        _input = ResolveInput(input);
        Assert.That(File.Exists(_input), $"Missing input: {_input}\nProject root: {ProjectRoot()}");
    }

    [Given(@"the system should generate output file at ""(.*)""")]
    public void Given_ExpectedSystemOutputPathIsResolved(string output)
    {
        _output = ResolveOutput(output);
    }

    
    [When(@"system verify and write results to ""(.*)""")]
    public void When_VerificationRunsAndResultsAreWritten(string results)
    {
        var baseResults = ResolveResults(results);
    WaitExists(_output, timeoutMs: 5000);
         var tag = "_" + RunTag();
    _output  = MakeVersionedCopy(_output,  tag);              
    _results = EnsureUniquePath(VersionPath(baseResults, tag)); 

    _pass = VerifyAndWrite(_input, _output, _results);
    }


    [Then(@"the results file should contain Expected, Actual, and PASS/FAIL")]
    public void Then_ResultsFileHasRequiredSectionsAndNoOutsidePoints()
    {
        Assert.That(File.Exists(_results), $"Missing results: {_results}");
        var t = File.ReadAllText(_results);
        StringAssert.Contains("Expected visited points", t);
        StringAssert.Contains("Actual visited points", t);
        StringAssert.Contains("Test result (PASS / FAIL)", t);

        var outside = FindOutsidePoints(_input, _output);
        if (outside.Count > 0)
        {
            AppendFailureDetails(_results, "Outside points (in Actual, outside Rectangle)", outside);
            Assert.Fail("Actual contains points outside Rectangle: " + List(outside));
        }

        var missing = FindMissingExpectedPoints(_input, _output);
        if (missing.Count > 0)
        {
            AppendFailureDetails(_results, "Missing expected in-bounds points", missing);
            Assert.Fail("Missing expected in-bounds points: " + List(missing));
        }
        Assert.IsTrue(_pass, $"Verification failed. See results: {_results}");
    }
}
