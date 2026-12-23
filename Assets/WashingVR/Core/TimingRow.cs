namespace WashingVR.Core
{
    public enum TimingGrade { Critical, Perfect, Great, Good, Miss }

    // Finer timing bands for the playfield and results table. The inner half of each
    // successful judgment window earns the same points as its outer half.
    public sealed class TimingRow
    {
        public int Critical { get; private set; }
        public int Perfect { get; private set; }
        public int Great { get; private set; }
        public int Good { get; private set; }
        public int Miss { get; internal set; }
        public int Count => Critical + Perfect + Great + Good + Miss;

        internal TimingGrade Record(long distance, long perfect, long good)
        {
            if (distance <= perfect / 2) { Critical++; return TimingGrade.Critical; }
            if (distance <= perfect) { Perfect++; return TimingGrade.Perfect; }
            if (distance <= (perfect + good) / 2) { Great++; return TimingGrade.Great; }
            Good++;
            return TimingGrade.Good;
        }

        readonly int weight;
        readonly long totalWeight;

        internal TimingRow(int weight, long totalWeight)
        {
            this.weight = weight;
            this.totalWeight = totalWeight;
        }

        public double LostPercent => (40.0 * (Great + Good) + 100.0 * Miss) * weight / totalWeight;
    }
}
