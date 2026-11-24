// Assets/Tests/Editor/UiCueQueueTests.cs
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S5-20 — Cola FIFO acotada de los avisos de interfaz de una sola voz.
/// El clip es solo una referencia: la cola nunca lo reproduce, solo guarda el orden de los avisos.
/// </summary>
public class UiCueQueueTests
{
    private static AudioClip Clip(string name) => AudioClip.Create(name, 64, 1, 44100, false);

    [Test]
    public void Dequeue_ReturnsTheClipsInTheOrderTheyWereEnqueued()
    {
        var queue = new UiCueQueue();
        AudioClip click = Clip("click");
        AudioClip error = Clip("error");
        AudioClip reset = Clip("reset");

        Assert.IsTrue(queue.TryEnqueue(click));
        Assert.IsTrue(queue.TryEnqueue(error));
        Assert.IsTrue(queue.TryEnqueue(reset));
        Assert.AreEqual(3, queue.Count);

        // Una sola voz, en serie: el clic, el error y el reinicio salen en el orden en que se encolaron.
        Assert.AreSame(click, queue.Dequeue());
        Assert.AreSame(error, queue.Dequeue());
        Assert.AreSame(reset, queue.Dequeue());
        Assert.AreEqual(0, queue.Count);
    }

    [Test]
    public void Dequeue_OnAnEmptyQueue_ReturnsNull()
    {
        Assert.IsNull(new UiCueQueue().Dequeue());
    }

    [Test]
    public void WhenTheQueueIsFull_TheIncomingCueIsDroppedAndTheOrderHolds()
    {
        var queue = new UiCueQueue(2);
        AudioClip first = Clip("first");
        AudioClip second = Clip("second");
        AudioClip third = Clip("third");

        Assert.IsTrue(queue.TryEnqueue(first));
        Assert.IsTrue(queue.TryEnqueue(second));
        Assert.IsFalse(queue.TryEnqueue(third), "la cola está llena");
        Assert.AreEqual(2, queue.Count);

        Assert.AreSame(first, queue.Dequeue());
        Assert.AreSame(second, queue.Dequeue());
    }

    [Test]
    public void Clear_DropsEverythingPending()
    {
        var queue = new UiCueQueue();
        Assert.IsTrue(queue.TryEnqueue(Clip("click")));

        queue.Clear();

        Assert.AreEqual(0, queue.Count);
        Assert.IsNull(queue.Dequeue());
    }
}
