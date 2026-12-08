using System;

namespace ESportsClub.Simulation
{
    // The shipped Unity 5 Mono generator uses a lag of 31. A seeded Unity 6 Random uses a different sequence.
    public sealed class LegacyMobaRandom : Random
    {
        private const int BufferSize = 55;
        private const int Modulus = int.MaxValue;
        private const int InitialValue = 161803398;
        private const double Scale = 1.0 / Modulus;

        private readonly int[] state = new int[BufferSize + 1];
        private int index;
        private int laggedIndex = 31;

        public LegacyMobaRandom(int seed) : base(0)
        {
            int previous = InitialValue - Math.Abs(seed);
            int value = 1;
            state[BufferSize] = previous;
            for (int i = 1; i < BufferSize; i++)
            {
                int slot = 21 * i % BufferSize;
                state[slot] = value;
                value = Subtract(previous, value);
                previous = state[slot];
            }

            for (int pass = 0; pass < 4; pass++)
                for (int slot = 1; slot <= BufferSize; slot++)
                    state[slot] = Subtract(state[slot], state[1 + (slot + 30) % BufferSize]);
        }

        public override int Next() => (int)(Sample() * Modulus);

        public override int Next(int maxValue)
        {
            if (maxValue < 0)
                throw new ArgumentOutOfRangeException(nameof(maxValue));
            return (int)(Sample() * maxValue);
        }

        public override int Next(int minValue, int maxValue)
        {
            if (minValue > maxValue)
                throw new ArgumentOutOfRangeException(nameof(maxValue));

            uint range = unchecked((uint)(maxValue - minValue));
            if (range <= 1)
                return minValue;
            return (int)((long)(uint)(Sample() * range) + minValue);
        }

        public override double NextDouble() => Sample();

        public override void NextBytes(byte[] buffer)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));
            NextBytes(buffer.AsSpan());
        }

        public override void NextBytes(Span<byte> buffer)
        {
            for (int item = 0; item < buffer.Length; item++)
                buffer[item] = (byte)(Sample() * 256);
        }

        protected override double Sample()
        {
            if (++index > BufferSize)
                index = 1;
            if (++laggedIndex > BufferSize)
                laggedIndex = 1;
            int sample = Subtract(state[index], state[laggedIndex]);
            state[index] = sample;
            return sample * Scale;
        }

        private static int Subtract(int left, int right)
        {
            int value = unchecked(left - right);
            return value < 0 ? value + Modulus : value;
        }
    }
}
