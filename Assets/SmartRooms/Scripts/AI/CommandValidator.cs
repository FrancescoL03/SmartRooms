using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// SmartRooms: decides whether a ranked intent may be executed.
// This component does not control any object or robot.
public class CommandValidator : MonoBehaviour
{
    public IntentRecognizer recognizer;
    public TextAsset validationFile;
    public TextAsset testFile;

    [Range(0f, 1f)] public float similarityThreshold = 0.50f;
    [Range(0f, 1f)] public float marginThreshold = 0.015f;
    public bool useLanguageFilter = true;

    [TextArea(2, 4)] public string testQuery = "Do not switch on the oven";

    public enum DecisionReason
    {
        Accepted, EmptyQuery, NoCandidate, InvalidScore,
        Negation, PossibleMultipleCommand, LowSimilarity, LowMargin
    }

    public class Decision
    {
        public bool accepted;
        public List<IntentRecognizer.IntentScore> ranking;
        public IntentData candidate;
        public float score;
        public float margin;
        public DecisionReason reason;
        // Only this property should be used by the future CommandManager.
        public IntentData ExecutableIntent => accepted ? candidate : null;
        public string PredictedId => ExecutableIntent != null ? ExecutableIntent.id : "NONE";
    }

    private static readonly Regex Negation = new Regex(
        @"\b(?:not|never|avoid|cannot|\w+n['’]t)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Multiple = new Regex(
        @"\b(?:and|or|then|also)\b|[;]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private bool running;

    // Public entry point for the future CommandManager.
    public Decision RecognizeAndValidate(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return new Decision { reason = DecisionReason.EmptyQuery };
        if (recognizer == null || !recognizer.IsReady)
            return new Decision { reason = DecisionReason.NoCandidate };
        var ranking = recognizer.Recognize(query);
        var decision = Validate(query, ranking);
        decision.ranking = ranking;
        return decision;
    }

    public Decision Validate(string query, List<IntentRecognizer.IntentScore> ranking)
    {
        return EvaluateDecision(query, ranking, similarityThreshold, marginThreshold, useLanguageFilter);
    }

    private static Decision EvaluateDecision(string query,
        List<IntentRecognizer.IntentScore> ranking, float minScore, float minMargin, bool languageFilter)
    {
        var result = new Decision();
        if (string.IsNullOrWhiteSpace(query))
        {
            result.reason = DecisionReason.EmptyQuery;
            return result;
        }
        if (ranking == null || ranking.Count < 2 || ranking[0] == null ||
            ranking[1] == null || ranking[0].intent == null)
        {
            result.reason = DecisionReason.NoCandidate;
            return result;
        }
        result.candidate = ranking[0].intent;
        result.score = ranking[0].score;
        result.margin = ranking[0].score - ranking[1].score;
        if (float.IsNaN(result.score) || float.IsInfinity(result.score) ||
            float.IsNaN(result.margin) || float.IsInfinity(result.margin) || result.margin < 0f ||
            float.IsNaN(minScore) || float.IsNaN(minMargin))
            result.reason = DecisionReason.InvalidScore;
        else if (languageFilter && Negation.IsMatch(query))
            result.reason = DecisionReason.Negation;
        else if (languageFilter && Multiple.IsMatch(query))
            result.reason = DecisionReason.PossibleMultipleCommand;
        else if (result.score < minScore)
            result.reason = DecisionReason.LowSimilarity;
        else if (result.margin < minMargin)
            result.reason = DecisionReason.LowMargin;
        else
        {
            result.accepted = true;
            result.reason = DecisionReason.Accepted;
        }
        return result;
    }

    [ContextMenu("Test Validated Query")]
    public void TestValidatedQuery()
    {
        if (!Application.isPlaying || running || recognizer == null || !recognizer.IsReady)
        {
            Debug.LogWarning("Validator not ready or evaluation running!");
            return;
        }
        var d = RecognizeAndValidate(testQuery);
        Debug.Log("VALIDATOR TEST\nQuery: " + testQuery +
            "\nCandidate: " + (d.candidate != null ? d.candidate.id : "NONE") +
            "\nScore: " + d.score.ToString("F4") + "\nMargin: " + d.margin.ToString("F4") +
            "\nDecision: " + (d.accepted ? "ACCEPTED" : "REJECTED") +
            "\nReason: " + d.reason + "\nExecutable intent: " + d.PredictedId);
    }

    [Serializable] private class Dataset
    {
        public int schemaVersion;
        public string split;
        public Sample[] samples;
    }
    [Serializable] private class Sample
    {
        public string query;
        public string expectedIntent;
        public string category;
    }

    // Compare the three policies with ONE inference per sample.
    [ContextMenu("Run Validator Validation")]
    public void RunValidatorValidation()
    {
        RunEvaluation(validationFile, "validation");
    }

    [ContextMenu("Run Validator Test")]
    public void RunValidatorTest()
    {
        // Freeze the selected configuration before evaluating held-out data.
        if (recognizer == null || recognizer.encoder == null ||
            recognizer.encoder.modelAsset == null ||
            recognizer.encoder.modelAsset.name != "MiniLMv12" ||
            recognizer.method != IntentRecognizer.SimilarityMethod.Centroid ||
            !Mathf.Approximately(similarityThreshold, 0.50f) ||
            !Mathf.Approximately(marginThreshold, 0.015f) || !useLanguageFilter)
        {
            Debug.LogError("Final test requires MiniLMv12, Centroid, thresholds 0.50 / 0.015 and language filter ON!");
            return;
        }
        RunEvaluation(testFile, "test");
    }

    private void RunEvaluation(TextAsset source, string split)
    {
        if (!Application.isPlaying || running || recognizer == null || !recognizer.IsReady || source == null)
        {
            Debug.LogWarning("Validator not ready, already running or evaluation file missing!");
            return;
        }
        Dataset data;
        try { data = JsonUtility.FromJson<Dataset>(source.text); }
        catch (Exception ex) { Debug.LogError(ex.Message); return; }
        if (data == null || data.schemaVersion != 1 || data.split != split ||
            data.samples == null || data.samples.Length == 0)
        {
            Debug.LogError("Expected " + split + ".json!");
            return;
        }
        var ids = new HashSet<string>();
        foreach (var intent in recognizer.datasetLoader.Dataset.intents) ids.Add(intent.id);
        foreach (var s in data.samples)
            if (s == null || string.IsNullOrWhiteSpace(s.query) ||
                (s.expectedIntent != "NONE" && !ids.Contains(s.expectedIntent)))
            { Debug.LogError("Invalid " + split + " sample!"); return; }
        StartCoroutine(Evaluate(data));
    }

    private class Counts
    {
        public int correctAccepted, wrongAccepted, validRejected, invalidRejected, invalidAccepted;
        public void Add(string expected, Decision d)
        {
            if (expected == "NONE") { if (d.accepted) invalidAccepted++; else invalidRejected++; }
            else if (!d.accepted) validRejected++;
            else if (d.PredictedId == expected) correctAccepted++;
            else wrongAccepted++;
        }
        public string Summary(string name)
        {
            int total = correctAccepted + wrongAccepted + validRejected + invalidRejected + invalidAccepted;
            return name + " | Accuracy: " + (100.0 * (correctAccepted + invalidRejected) / total).ToString("F2") + "%" +
                "\nValid correctly accepted: " + correctAccepted +
                "\nValid incorrectly accepted: " + wrongAccepted +
                "\nValid rejected: " + validRejected +
                "\nUnsupported rejected: " + invalidRejected +
                "\nUnsupported accepted: " + invalidAccepted;
        }
    }

    private IEnumerator Evaluate(Dataset data)
    {
        running = true;
        var chosenMethod = recognizer.method;
        float minScore = similarityThreshold, minMargin = marginThreshold;
        bool languageFilter = useLanguageFilter;
        var names = new[] { "Pure", "Thresholds", "Hybrid" };
        var counts = new[] { new Counts(), new Counts(), new Counts() };
        var csv = new StringBuilder("model,method,policy,similarityThreshold,marginThreshold,languageFilter,query,expectedIntent,category,candidate,score,margin,predictedIntent,accepted,reason\n");
        try
        {
            Debug.Log("VALIDATOR " + data.split.ToUpperInvariant() + " STARTED | Samples: " + data.samples.Length +
                " | Method: " + chosenMethod);
            foreach (var sample in data.samples)
            {
                // Freeze the scoring method during the run, even if Inspector changes.
                recognizer.method = chosenMethod;
                var ranking = recognizer.Recognize(sample.query);
                var decisions = new[] {
                    EvaluateDecision(sample.query, ranking, -2f, -2f, false),
                    EvaluateDecision(sample.query, ranking, minScore, minMargin, false),
                    EvaluateDecision(sample.query, ranking, minScore, minMargin, languageFilter)
                };
                for (int i = 0; i < decisions.Length; i++)
                {
                    var d = decisions[i];
                    counts[i].Add(sample.expectedIntent, d);
                    csv.AppendLine(string.Join(",", new[] {
                        Csv(recognizer.encoder.modelAsset.name), Csv(chosenMethod.ToString()), Csv(names[i]),
                        i == 0 ? "" : Number(minScore), i == 0 ? "" : Number(minMargin),
                        (i == 2 && languageFilter) ? "true" : "false", Csv(sample.query), Csv(sample.expectedIntent), Csv(sample.category),
                        Csv(d.candidate != null ? d.candidate.id : "NONE"), Number(d.score), Number(d.margin),
                        Csv(d.PredictedId), d.accepted ? "true" : "false", Csv(d.reason.ToString())
                    }));
                }
                yield return null;
            }
            for (int i = 0; i < counts.Length; i++) Debug.Log(counts[i].Summary(names[i]));
            string folder = Path.Combine(Application.persistentDataPath, "EvaluationResults");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "validator_" + data.split + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".csv");
            File.WriteAllText(path, csv.ToString(), new UTF8Encoding(false));
            Debug.Log("VALIDATOR " + data.split.ToUpperInvariant() + " COMPLETED\nRows: " + (3 * data.samples.Length) + "\nCSV: " + path);
        }
        finally { recognizer.method = chosenMethod; running = false; }
    }

    private static string Number(float x) => x.ToString("R", CultureInfo.InvariantCulture);
    private static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
}