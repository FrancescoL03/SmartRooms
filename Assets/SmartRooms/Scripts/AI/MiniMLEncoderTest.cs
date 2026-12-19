
using UnityEngine;

public class MiniLMEncoderTest : MonoBehaviour
{
    public MiniLMEncoder encoder;

    void Start()
    {
        float[] a = encoder.Encode(
            "That is a happy person"
        );

        float[] b = encoder.Encode(
            "That is a happy dog"
        );

        float similarity = 0f;
        float norm = 0f;

        for (int i = 0; i < a.Length; i++)
        {
            similarity += a[i] * b[i];
            norm += a[i] * a[i];
        }

        Debug.Log(
            "ENCODER TEST COMPLETED\n" +
            "Embedding dimensions: " + a.Length + "\n" +
            "Embedding norm: " + Mathf.Sqrt(norm) + "\n" +
            "Cosine similarity: " + similarity
        );
    }
}
