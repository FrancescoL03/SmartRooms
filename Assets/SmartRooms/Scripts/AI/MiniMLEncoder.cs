
using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;

public class MiniLMEncoder : MonoBehaviour
{
    public ModelAsset modelAsset;
    public TextAsset vocabAsset;

    public BackendType backend = BackendType.GPUCompute;

    public const int FEATURES = 384;

    private const int START_TOKEN = 101;
    private const int END_TOKEN = 102;
    private const int UNKNOWN_TOKEN = 100;

    private Dictionary<string, int> vocabulary;

    private Worker engine;

    public bool IsInitialized => engine != null;


    // Inizializzazione del modello
    public void Initialize()
    {
        if (IsInitialized)
            return;

        if (modelAsset == null || vocabAsset == null)
        {
            throw new InvalidOperationException(
                "Model or vocabulary not assigned!"
            );
        }

        LoadVocabulary();

        engine = CreateMLModel();

        Debug.Log("MINILM ENCODER INITIALIZED");
    }


    // Caricamento del vocabolario
    private void LoadVocabulary()
    {
        vocabulary = new Dictionary<string, int>();

        string[] lines = vocabAsset.text.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string token = lines[i].TrimEnd('\r');

            if (token.Length > 0)
                vocabulary[token] = i;
        }
    }


    // Tokenizzazione WordPiece semplificata
    private List<int> GetTokens(string text)
    {
        string[] words = text.ToLowerInvariant().Split(
            (char[])null,
            StringSplitOptions.RemoveEmptyEntries
        );

        var ids = new List<int> { START_TOKEN };

        foreach (string word in words)
        {
            int start = 0;
            var wordTokens = new List<int>();

            bool failed = false;

            while (start < word.Length)
            {
                int end = word.Length;
                bool found = false;

                while (end > start)
                {
                    string subword = word.Substring(
                        start, end - start
                    );

                    if (start > 0)
                        subword = "##" + subword;

                    if (vocabulary.TryGetValue(
                        subword, out int tokenId))
                    {
                        wordTokens.Add(tokenId);

                        start = end;
                        found = true;

                        break;
                    }

                    end--;
                }

                if (!found)
                {
                    failed = true;
                    break;
                }
            }

            if (failed)
                ids.Add(UNKNOWN_TOKEN);
            else
                ids.AddRange(wordTokens);
        }

        ids.Add(END_TOKEN);

        return ids;
    }


    // Creazione del modello di inferenza
    private Worker CreateMLModel()
    {
        var model = ModelLoader.Load(modelAsset);

        var graph = new FunctionalGraph();

        var inputs = graph.AddInputs(model);

        var tokenEmbeddings =
            Functional.Forward(model, inputs)[0];

        var attentionMask = inputs[1];

        var output = MeanPooling(
            tokenEmbeddings,
            attentionMask
        );

        var compiledModel = graph.Compile(output);

        return new Worker(compiledModel, backend);
    }


    // Mean Pooling e normalizzazione L2
    private FunctionalTensor MeanPooling(
        FunctionalTensor tokenEmbeddings,
        FunctionalTensor attentionMask)
    {
        var mask = attentionMask.Unsqueeze(-1)
            .BroadcastTo(new[] { FEATURES });

        var sum = Functional.ReduceSum(
            tokenEmbeddings * mask, 1
        );

        var mean = sum /
            (Functional.ReduceSum(mask, 1) + 1e-9f);

        var norm = Functional.Sqrt(
            Functional.ReduceSum(
                Functional.Square(mean), 1, true
            )
        );

        return mean / norm;
    }


    // Generazione dell'embedding di una frase
    public float[] Encode(string sentence)
    {
        if (string.IsNullOrWhiteSpace(sentence))
        {
            throw new ArgumentException(
                "Sentence cannot be empty!"
            );
        }

        Initialize();

        List<int> tokenList = GetTokens(sentence);

        int N = tokenList.Count;

        using var inputIds = new Tensor<int>(
            new TensorShape(1, N),
            tokenList.ToArray()
        );

        using var tokenTypeIds = new Tensor<int>(
            new TensorShape(1, N),
            new int[N]
        );

        int[] mask = new int[N];

        for (int i = 0; i < N; i++)
            mask[i] = 1;

        using var attentionMask = new Tensor<int>(
            new TensorShape(1, N),
            mask
        );

        engine.Schedule(
            inputIds,
            attentionMask,
            tokenTypeIds
        );

        var output = engine.PeekOutput() as Tensor<float>;

        return output.DownloadToArray();
    }


    // Liberazione delle risorse
    public void Release()
    {
        engine?.Dispose();
        engine = null;
    }

    private void OnDestroy()
    {
        Release();
    }
}
