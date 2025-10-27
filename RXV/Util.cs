namespace RXV
{
    internal static class Util
    {
        public static double Rand01()
        {
            return Random.Shared.NextDouble();
        }

        public static double Step(double edge, double x)
        {
            return Convert.ToDouble(x >= edge);
        }

        public static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}