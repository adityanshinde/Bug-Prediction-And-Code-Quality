public class RiskService
{
    public (int score, string level) CalculateRisk(Dictionary<string, double> metrics)
    {
        metrics = metrics ?? new Dictionary<string, double>();

        double bugs = metrics.ContainsKey("bugs") ? metrics["bugs"] : 0;
        double vulnerabilities = metrics.ContainsKey("vulnerabilities") ? metrics["vulnerabilities"] : 0;
        double codeSmells = metrics.ContainsKey("code_smells") ? metrics["code_smells"] : 0;
        double coverage = metrics.ContainsKey("coverage") ? metrics["coverage"] : 100;
        double duplication = metrics.ContainsKey("duplicated_lines_density") ? metrics["duplicated_lines_density"] : 0;

        var score = (int)Math.Round((bugs * 5) + (vulnerabilities * 10) + (codeSmells * 2) + (coverage < 60 ? 15 : 0) + (duplication > 10 ? 10 : 0));

        string level;
        if (score <= 30) level = "LOW";
        else if (score <= 60) level = "MEDIUM";
        else level = "HIGH";

        return (score, level);
    }
}
