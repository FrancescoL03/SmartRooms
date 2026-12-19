
using System;

[Serializable]
public class IntentDataset
{
    public int schemaVersion;
    public string language;
    public IntentData[] intents;
}

[Serializable]
public class IntentData
{
    public string id;
    public string room;
    public string target;
    public string action;
    public string[] referenceSentences;
}
