using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;

public class RunMiniLM : MonoBehaviour
{
    public ModelAsset modelAsset;
    public TextAsset vocabAsset;
    const BackendType backend = BackendType.GPUCompute;

    
    private string[] intentNames =
    {
        "BEDROOM_LIGHTS_ON",
        "BEDROOM_LIGHTS_OFF",
        "KITCHEN_LIGHTS_ON",
        "BEDROOM_DOOR_OPEN"
    };

    private string[][] referenceSentences =
    {
        new string[]
        {
            "Turn on the bedroom lights",
            "Light up the bedroom",
            "Activate the bedroom lighting",
            "Make the bedroom brighter"
        },

        new string[]
        {
            "Turn off the bedroom lights",
            "Switch the bedroom lights off",
            "Deactivate the bedroom lighting",
            "Make the bedroom dark"
        },

        new string[]
        {
            "Turn on the kitchen lights",
            "Light up the kitchen",
            "Activate the kitchen lighting",
            "Make the kitchen brighter"
        },

        new string[]
        {
            "Open the bedroom door",
            "Open the door to the bedroom",
            "Unclose the bedroom door",
            "Let me into the bedroom"
        }
    };

    private string[] testQueries =
    {
        "Please switch the lights on in the bedroom",
        "Can you illuminate my bedroom",

        "Please extinguish the bedroom lights",
        "I want the bedroom lights switched off",

        "Could you turn the kitchen lights on",
        "I need more light in the kitchen",

        "Please open my bedroom door",
        "Can you let me enter the bedroom",

        "Play some music",
        "Switch off the kitchen lights",
        "Close the bedroom door",
        "Do not turn on the bedroom lights"
    };


    // similarity = 0.695
    //string string2 = "That is a very happy person"; // similarity = 0.943
    //string string2 = "Today is a sunny day"; // similarity = 0.257

    //Special tokens
    const int START_TOKEN = 101;
    const int END_TOKEN = 102;

    //Store the vocabulary
    string[] tokens;

    const int FEATURES = 384; //size of feature space

    Worker engine;

    
    void Start()
    {
        var allTokens = vocabAsset.text.Split('\n');
        var tokenList = new List<string>();

        foreach (var line in allTokens)
        {
            var trimmed = line.TrimEnd('\r');

            if (trimmed.Length > 0)
                tokenList.Add(trimmed);
        }

        tokens = tokenList.ToArray();

        try
        {
            Debug.Log("EXPERIMENT 3 STARTED");

            engine = CreateMLModel();

            RunReferenceExperiment();

            Debug.Log("EXPERIMENT 3 COMPLETED");
        }
        finally
        {
            engine?.Dispose();
            engine = null;
        }
    }

    
    float[] GetEmbedding(List<int> tokenList)
    {
        int N = tokenList.Count;

        using var input_ids = new Tensor<int>(
            new TensorShape(1, N),
            tokenList.ToArray()
        );

        using var token_type_ids = new Tensor<int>(
            new TensorShape(1, N),
            new int[N]
        );

        int[] mask = new int[N];

        for (int i = 0; i < mask.Length; i++)
        {
            mask[i] = 1;
        }

        using var attention_mask = new Tensor<int>(
            new TensorShape(1, N),
            mask
        );

        engine.Schedule(
            input_ids,
            attention_mask,
            token_type_ids
        );

        var output = engine.PeekOutput() as Tensor<float>;

        return output.DownloadToArray();
    }


    Worker CreateMLModel()
    {
        var model = ModelLoader.Load(modelAsset);
        var graph = new FunctionalGraph();
        var inputs = graph.AddInputs(model);
        var tokenEmbeddings = Functional.Forward(model, inputs)[0];
        var attention_mask = inputs[1];
        var output = MeanPooling(tokenEmbeddings, attention_mask);
        var modelWithMeanPooling = graph.Compile(output);

        return new Worker(modelWithMeanPooling, backend);
    }

    //Get average of token embeddings taking into account the attention mask
    FunctionalTensor MeanPooling(FunctionalTensor tokenEmbeddings, FunctionalTensor attentionMask)
    {
        var mask = attentionMask.Unsqueeze(-1).BroadcastTo(new[] { FEATURES }); //shape=(1,N,FEATURES)
        var A = Functional.ReduceSum(tokenEmbeddings * mask, 1); //shape=(1,FEATURES)
        var B = A / (Functional.ReduceSum(mask, 1) + 1e-9f); //shape=(1,FEATURES)
        var C = Functional.Sqrt(Functional.ReduceSum(Functional.Square(B), 1, true)); //shape=(1,FEATURES)
        return B / C; //shape=(1,FEATURES)
    }

    List<int> GetTokens(string text)
    {
        //split over whitespace
        string[] words = text.ToLower().Split(null);

        var ids = new List<int>
        {
            START_TOKEN
        };

        string s = "";

        foreach (var word in words)
        {
            int start = 0;
            for (int i = word.Length; i >= 0; i--)
            {
                string subword = start == 0 ? word.Substring(start, i) : "##" + word.Substring(start, i - start);
                int index = Array.IndexOf(tokens, subword);
                if (index >= 0)
                {
                    ids.Add(index);
                    s += subword + " ";
                    if (i == word.Length) break;
                    start = i;
                    i = word.Length + 1;
                }
            }
        }

        ids.Add(END_TOKEN);

        Debug.Log("Tokenized sentence = " + s);

        return ids;
    }

    void OnDestroy()
    {
        engine?.Dispose();
        engine = null;
    }


    void RunReferenceExperiment()
    {
        int n = intentNames.Length;

        var embeddings = new List<float[]>[n];
        var centroids = new float[n][];

        // Calcolo degli embedding di riferimento
        for (int i = 0; i < n; i++)
        {
            embeddings[i] = new List<float[]>();

            foreach (string sentence in referenceSentences[i])
            {
                embeddings[i].Add(EncodeSentence(sentence));
            }

            centroids[i] = CalculateCentroid(embeddings[i]);
        }

        // Analisi delle richieste di test
        foreach (string query in testQueries)
        {
            float[] queryEmbedding = EncodeSentence(query);

            float[] scoresA = new float[n];
            float[] scoresB = new float[n];
            float[] scoresC = new float[n];

            for (int i = 0; i < n; i++)
            {
                // A - Single Reference
                scoresA[i] = DotProduct(
                    queryEmbedding,
                    embeddings[i][0]
                );

                // B - Maximum Similarity
                scoresB[i] = float.NegativeInfinity;

                foreach (float[] reference in embeddings[i])
                {
                    float score = DotProduct(
                        queryEmbedding, reference
                    );

                    scoresB[i] = Mathf.Max(scoresB[i], score);
                }

                // C - Centroid Similarity
                scoresC[i] = DotProduct(
                    queryEmbedding,
                    centroids[i]
                );
            }

            Debug.Log("QUERY: " + query);

            PrintResults("A - SINGLE", scoresA);
            PrintResults("B - MAXIMUM", scoresB);
            PrintResults("C - CENTROID", scoresC);
        }
    }

    float[] EncodeSentence(string sentence)
    {
        var sentenceTokens = GetTokens(sentence);

        return GetEmbedding(sentenceTokens);
    }

    float[] CalculateCentroid(List<float[]> embeddings)
    {
        float[] centroid = new float[FEATURES];

        // Somma degli embedding
        foreach (float[] embedding in embeddings)
        {
            for (int i = 0; i < FEATURES; i++)
            {
                centroid[i] += embedding[i];
            }
        }

        // Calcolo della media
        for (int i = 0; i < FEATURES; i++)
        {
            centroid[i] /= embeddings.Count;
        }

        // Normalizzazione L2
        float norm = 0f;

        for (int i = 0; i < FEATURES; i++)
        {
            norm += centroid[i] * centroid[i];
        }

        norm = Mathf.Sqrt(norm);

        if (norm > 0f)
        {
            for (int i = 0; i < FEATURES; i++)
            {
                centroid[i] /= norm;
            }
        }

        return centroid;
    }

    float DotProduct(float[] a, float[] b)
    {
        float score = 0f;

        for (int i = 0; i < a.Length; i++)
        {
            score += a[i] * b[i];
        }

        return score;
    }

    void PrintResults(string method, float[] scores)
    {
        var ranking = new List<int>();

        for (int i = 0; i < scores.Length; i++)
        {
            ranking.Add(i);
        }

        ranking.Sort(
            (a, b) => scores[b].CompareTo(scores[a])
        );

        int best = ranking[0];
        int second = ranking[1];

        float margin = scores[best] - scores[second];

        string result = method + " | ";

        for (int i = 0; i < scores.Length; i++)
        {
            result += "C" + (i + 1) + ": "
                + scores[i].ToString("F4") + " | ";
        }

        result += "Best: C" + (best + 1);
        result += " | Margin: " + margin.ToString("F4");

        Debug.Log(result);
    }

}
