using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

public class IntentEvaluator : MonoBehaviour
{
    public IntentRecognizer recognizer;
    public TextAsset validationFile;
    public TextAsset testFile;

    private bool running;

    [Serializable]
    private class EvaluationDataset
    {
        public int schemaVersion;
        public string language;
        public string split;
        public EvaluationSample[] samples;
    }

    [Serializable]
    private class EvaluationSample
    {
        public string query;
        public string expectedIntent;
        public string category;
    }

    [ContextMenu("Run Validation")]
    public void RunValidation()
    {
        RunEvaluation(validationFile, "validation");
    }

    [ContextMenu("Run Test")]
    public void RunTest()
    {
        RunEvaluation(testFile, "test");
    }

    private void RunEvaluation(TextAsset source, string split)
    {
        if (!Application.isPlaying || !recognizer || !recognizer.IsReady)
        {
            Debug.LogWarning("Intent recognizer not ready!");
            return;
        }

        if (running)
        {
            Debug.LogWarning("Evaluation already running!");
            return;
        }

        if (!source)
        {
            Debug.LogError(split + " file not assigned!");
            return;
        }

        var dataset = JsonUtility.FromJson<EvaluationDataset>(source.text);
        if (dataset == null || dataset.schemaVersion != 1 ||
            dataset.split != split || dataset.samples == null ||
            dataset.samples.Length == 0)
        {
            Debug.LogError("Invalid " + split + " dataset!");
            return;
        }

        var knownIds = new HashSet<string>();
        foreach (var intent in recognizer.datasetLoader.Dataset.intents)
            knownIds.Add(intent.id);

        foreach (var sample in dataset.samples)
        {
            if (sample == null || string.IsNullOrWhiteSpace(sample.query) ||
                (sample.expectedIntent != "NONE" && !knownIds.Contains(sample.expectedIntent)))
            {
                Debug.LogError("Invalid " + split + " sample!");
                return;
            }
        }

        StartCoroutine(Evaluate(dataset));
    }

    private IEnumerator Evaluate(EvaluationDataset dataset)
    {
        running = true;
        var previousMethod = recognizer.method;
        var csv = new StringBuilder();
        csv.AppendLine("model,split,method,query,expectedIntent,category,top1Intent,top1Score,top2Intent,top2Score,margin,elapsedMs");

        try
        {
            Debug.Log(dataset.split.ToUpperInvariant() + " STARTED | Samples: " + dataset.samples.Length);
            string model = recognizer.encoder.modelAsset.name;
            int rows = 0;

            foreach (IntentRecognizer.SimilarityMethod method in
                     Enum.GetValues(typeof(IntentRecognizer.SimilarityMethod)))
            {
                recognizer.method = method;
                int validCount = 0;
                int validCorrect = 0;
                int unsupportedCount = 0;
                double marginSum = 0;
                double elapsedSum = 0;

                foreach (var sample in dataset.samples)
                {
                    var timer = Stopwatch.StartNew();
                    var results = recognizer.Recognize(sample.query);
                    timer.Stop();

                    var first = results[0];
                    var second = results[1];
                    float margin = first.score - second.score;
                    double elapsed = timer.Elapsed.TotalMilliseconds;

                    if (sample.expectedIntent == "NONE")
                    {
                        unsupportedCount++;
                    }
                    else
                    {
                        validCount++;
                        if (first.intent.id == sample.expectedIntent)
                            validCorrect++;
                        marginSum += margin;
                    }
                    elapsedSum += elapsed;

                    csv.AppendLine(string.Join(",", new[] {
                        Csv(model), Csv(dataset.split), Csv(method.ToString()),
                        Csv(sample.query), Csv(sample.expectedIntent), Csv(sample.category),
                        Csv(first.intent.id), Number(first.score),
                        Csv(second.intent.id), Number(second.score), Number(margin),
                        elapsed.ToString("R", CultureInfo.InvariantCulture)
                    }));
                    rows++;

                    // Distribute the evaluation across frames.
                    yield return null;
                }

                Debug.Log(
                    dataset.split.ToUpperInvariant() + " | " + method + "\n" +
                    "Valid commands correct: " + validCorrect + "/" + validCount + "\n" +
                    "Valid accuracy: " + (validCount > 0 ? 100.0 * validCorrect / validCount : 0).ToString("F2") + "%\n" +
                    "Overall accuracy without rejection: " + (100.0 * validCorrect / dataset.samples.Length).ToString("F2") + "%\n" +
                    "Unsupported commands assigned a candidate: " + unsupportedCount + "/" + unsupportedCount + "\n" +
                    "Mean margin on valid commands: " + (validCount > 0 ? marginSum / validCount : 0).ToString("F4") + "\n" +
                    "Mean recognition time: " + (elapsedSum / dataset.samples.Length).ToString("F2") + " ms"
                );
            }

            string directory = Path.Combine(Application.persistentDataPath, "EvaluationResults");
            Directory.CreateDirectory(directory);
            string filename = dataset.split + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".csv";
            string path = Path.Combine(directory, filename);
            File.WriteAllText(path, csv.ToString(), new UTF8Encoding(false));
            Debug.Log(dataset.split.ToUpperInvariant() + " COMPLETED\nRows: " + rows + "\nCSV: " + path);
        }
        finally
        {
            recognizer.method = previousMethod;
            running = false;
        }
    }

    private static string Number(float value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    private static string Csv(string value)
    {
        return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    }
}
