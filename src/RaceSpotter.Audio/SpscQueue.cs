namespace RaceSpotter.Audio;

/// <summary>
/// Fila de um produtor e um consumidor, sem trava e sem alocação após a construção.
/// Usada para passar comandos da thread de telemetria para a thread de áudio.
/// </summary>
internal sealed class SpscQueue<T>
    where T : struct
{
    private readonly T[] _buffer;
    private readonly int _mask;
    private long _head; // próximo a ler (consumidor)
    private long _tail; // próximo a escrever (produtor)

    public SpscQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        var size = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)capacity);
        _buffer = new T[size];
        _mask = size - 1;
    }

    public int Capacity => _buffer.Length;

    /// <summary>Somente o produtor chama.</summary>
    public bool TryEnqueue(in T item)
    {
        var tail = Volatile.Read(ref _tail);
        if (tail - Volatile.Read(ref _head) >= _buffer.Length)
        {
            return false;
        }

        _buffer[tail & _mask] = item;
        Volatile.Write(ref _tail, tail + 1);
        return true;
    }

    /// <summary>Somente o consumidor chama.</summary>
    public bool TryDequeue(out T item)
    {
        var head = Volatile.Read(ref _head);
        if (head == Volatile.Read(ref _tail))
        {
            item = default;
            return false;
        }

        item = _buffer[head & _mask];
        _buffer[head & _mask] = default; // solta referências guardadas no item
        Volatile.Write(ref _head, head + 1);
        return true;
    }
}
