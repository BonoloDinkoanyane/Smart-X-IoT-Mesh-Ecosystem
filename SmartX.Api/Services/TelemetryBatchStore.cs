namespace SmartX.Api.Services;

// This class buffers raw telemetry batches before they're pushed to permanent storage
// Each ESP32 node reports on its own schedule, so raw batches arrive as
// unevenly sized runs no batch is forced to pad to the widest row

// Jagged array syntax and behaviour: Microsoft Learn, "Arrays (C# reference)"
// https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/arrays
//[ Accessed: 10 September 2026]
public class TelemetryBatchStore
{
    // Row = one ingestion batch, column = one raw reading in that batch
    // Row lengths differ on purpose, batch size depends on how many packets
    // a node sent in that time window
    private readonly double[][] _rawBatches;
    private readonly int _batchSize;
    private int _nextBatchIndex;
    private List<double> _currentBatch = new();

    public TelemetryBatchStore(int batchCount, int batchSize)
    {
        _rawBatches = new double[batchCount][];
        _batchSize = batchSize;
    }


    // this method flattens the jagged raw batches into an optimised List<double> for downstream
    // filtering/sorting
    // it skips any batch slot that never received data
    public List<double> TransferToOptimisedList()
    {
        var result = new List<double>();

        foreach (var batch in _rawBatches)
        {
            if (batch is null) continue; // the empty slot is never populated
            result.AddRange(batch);
        }

        result.AddRange(_currentBatch); //includes readingsot yet sealed

        return result;
    }

    // Adds one live reading to the batch currently being filled
    // Once it reaches the configured batch size, the batch seals into the jagged array and a
    // fresh one starts
    public void AppendReading(double value)
    {
        _currentBatch.Add(value);

        if (_currentBatch.Count >= _batchSize)
        {
            SealCurrentBatch();
        }
    }

    private void SealCurrentBatch()
    {
        if (_nextBatchIndex < _rawBatches.Length)
        {
            _rawBatches[_nextBatchIndex] = _currentBatch.ToArray();
            _nextBatchIndex++;
        }

        _currentBatch = new List<double>();
    }
}
  

