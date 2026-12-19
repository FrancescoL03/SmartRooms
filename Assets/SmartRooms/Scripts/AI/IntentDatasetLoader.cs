
using System.Collections.Generic;
using UnityEngine;

public class IntentDatasetLoader : MonoBehaviour
{
    public TextAsset intentsFile;

    public IntentDataset Dataset { get; private set; }

    void Awake()
    {
        LoadDataset();
    }

    public void LoadDataset()
    {
        if (intentsFile == null)
        {
            Debug.LogError("Intent JSON file not assigned!");
            return;
        }

        Dataset = JsonUtility.FromJson<IntentDataset>(
            intentsFile.text
        );

        if (Dataset == null || Dataset.intents == null)
        {
            Debug.LogError("Invalid intent dataset!");
            return;
        }

        int totalSentences = 0;
        var ids = new HashSet<string>();

        foreach (IntentData intent in Dataset.intents)
        {
            if (!ids.Add(intent.id))
            {
                Debug.LogError("Duplicate intent: " + intent.id);
                return;
            }

            if (intent.referenceSentences == null ||
                intent.referenceSentences.Length == 0)
            {
                Debug.LogError(
                    "Missing references: " + intent.id
                );
                return;
            }

            totalSentences += intent.referenceSentences.Length;
        }

        Debug.Log(
            "DATASET LOADED SUCCESSFULLY\n" +
            "Schema version: " + Dataset.schemaVersion + "\n" +
            "Language: " + Dataset.language + "\n" +
            "Total intents: " + Dataset.intents.Length + "\n" +
            "Total reference sentences: " + totalSentences
        );
    }
}
