
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class IntentRecognizer : MonoBehaviour
{
    public IntentDatasetLoader datasetLoader;
    public MiniLMEncoder encoder;

    public enum SimilarityMethod
    {
        Single,
        Maximum,
        Centroid
    }

    public SimilarityMethod method = SimilarityMethod.Maximum;

    [TextArea(2, 4)]
    public string testQuery = "Please light the candles in the bedroom";

    public bool IsReady { get; private set; }

    private class CachedIntent
    {
        public IntentData intent;
        public List<float[]> embeddings;
        public float[] centroid;
    }

    public class IntentScore
    {
        public IntentData intent;
        public float score;
    }

    private List<CachedIntent> cachedIntents =
        new List<CachedIntent>();


    IEnumerator Start()
    {
        yield return BuildIndex();

        if (IsReady)
            TestQuery();
    }


    // Generazione degli embedding di riferimento
    private IEnumerator BuildIndex()
    {
        IsReady = false;
        cachedIntents.Clear();

        if (datasetLoader == null || encoder == null)
        {
            Debug.LogError("Missing AI components!");
            yield break;
        }

        if (datasetLoader.Dataset == null ||
            datasetLoader.Dataset.intents == null ||
            datasetLoader.Dataset.intents.Length == 0)
        {
            Debug.LogError("Dataset not available!");
            yield break;
        }

        Debug.Log("BUILDING INTENT INDEX...");

        float startTime = Time.realtimeSinceStartup;

        encoder.Initialize();

        IntentData[] intents = datasetLoader.Dataset.intents;

        int totalEmbeddings = 0;

        foreach (IntentData intent in intents)
        {
            if (intent.referenceSentences == null ||
                intent.referenceSentences.Length == 0)
            {
                Debug.LogError("Missing intent references!");
                yield break;
            }

            var cached = new CachedIntent
            {
                intent = intent,
                embeddings = new List<float[]>()
            };

            foreach (string sentence in intent.referenceSentences)
            {
                cached.embeddings.Add(
                    encoder.Encode(sentence)
                );

                totalEmbeddings++;

                // Permette a Unity di aggiornare la scena
                yield return null;
            }

            cached.centroid =
                CalculateCentroid(cached.embeddings);

            cachedIntents.Add(cached);

            Debug.Log(
                "Indexed: " + intent.id +
                " (" + cachedIntents.Count +
                "/" + intents.Length + ")"
            );
        }

        IsReady = true;

        float elapsed =
            Time.realtimeSinceStartup - startTime;

        Debug.Log(
            "INTENT RECOGNIZER READY\n" +
            "Total intents: " + cachedIntents.Count + "\n" +
            "Total embeddings: " + totalEmbeddings + "\n" +
            "Initialization time: " +
            elapsed.ToString("F2") + " seconds"
        );
    }


    // Riconoscimento e ordinamento degli intenti
    public List<IntentScore> Recognize(string query)
    {
        if (!IsReady)
        {
            throw new InvalidOperationException(
                "Intent recognizer not ready!"
            );
        }

        float[] queryEmbedding = encoder.Encode(query);

        var results = new List<IntentScore>();

        foreach (CachedIntent cached in cachedIntents)
        {
            float score;

            switch (method)
            {
                case SimilarityMethod.Single:

                    score = DotProduct(
                        queryEmbedding,
                        cached.embeddings[0]
                    );

                    break;

                case SimilarityMethod.Maximum:

                    score = float.NegativeInfinity;

                    foreach (float[] reference in cached.embeddings)
                    {
                        score = Mathf.Max(
                            score,
                            DotProduct(queryEmbedding, reference)
                        );
                    }

                    break;

                case SimilarityMethod.Centroid:

                    score = DotProduct(
                        queryEmbedding,
                        cached.centroid
                    );

                    break;

                default:
                    throw new InvalidOperationException(
                        "Invalid similarity method!"
                    );
            }

            results.Add(new IntentScore
            {
                intent = cached.intent,
                score = score
            });
        }

        results.Sort(
            (a, b) => b.score.CompareTo(a.score)
        );

        return results;
    }


    // Calcolo del centroide normalizzato
    private float[] CalculateCentroid(List<float[]> embeddings)
    {
        float[] centroid = new float[embeddings[0].Length];

        foreach (float[] embedding in embeddings)
        {
            for (int i = 0; i < centroid.Length; i++)
            {
                centroid[i] += embedding[i];
            }
        }

        float norm = 0f;

        for (int i = 0; i < centroid.Length; i++)
        {
            centroid[i] /= embeddings.Count;

            norm += centroid[i] * centroid[i];
        }

        norm = Mathf.Sqrt(norm);

        if (norm > 0f)
        {
            for (int i = 0; i < centroid.Length; i++)
            {
                centroid[i] /= norm;
            }
        }

        return centroid;
    }


    // Prodotto scalare tra embedding normalizzati
    private float DotProduct(float[] a, float[] b)
    {
        float score = 0f;

        for (int i = 0; i < a.Length; i++)
        {
            score += a[i] * b[i];
        }

        return score;
    }


    // Test manuale dall'Inspector
    [ContextMenu("Test Query")]
    public void TestQuery()
    {
        if (!Application.isPlaying || !IsReady)
        {
            Debug.LogWarning("Intent recognizer not ready!");
            return;
        }

        if (string.IsNullOrWhiteSpace(testQuery))
        {
            Debug.LogWarning("Empty query!");
            return;
        }

        List<IntentScore> results = Recognize(testQuery);

        string output =
            "QUERY: " + testQuery + "\n" +
            "METHOD: " + method + "\n\n";

        int topCount = Mathf.Min(5, results.Count);

        for (int i = 0; i < topCount; i++)
        {
            output +=
                (i + 1) + ". " +
                results[i].intent.id + ": " +
                results[i].score.ToString("F4") + "\n";
        }

        IntentScore best = results[0];

        output += "\nBEST CANDIDATE: " + best.intent.id;
        output += "\nRoom: " + best.intent.room;
        output += "\nTarget: " + best.intent.target;
        output += "\nAction: " + best.intent.action;

        if (results.Count > 1)
        {
            float margin =
                results[0].score - results[1].score;

            output += "\nMargin: " + margin.ToString("F4");
        }

        Debug.Log(output);
    }
}
