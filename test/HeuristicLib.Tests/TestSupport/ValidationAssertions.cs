namespace HEAL.HeuristicLib.Tests.TestSupport;

internal static class ValidationAssertions
{
    extension(ValidationDiagnostic diagnostic)
    {
        internal void ShouldReport(string code, string path, string message)
        {
            (diagnostic.Code, diagnostic.Path, diagnostic.Message).ShouldBe((code, path, message));
        }
    }
}
