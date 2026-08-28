using System;

namespace Demo
{
    internal static class Program
    {
        private static int Add(int x, int y)
        {
            int z = x + y;
            return z;
        }

        private static int Fib(int n)
        {
            if (n < 2) return n;
            return Fib(n - 1) + Fib(n - 2);
        }

        private static void Main()
        {
            int a = 1;
            int b = 2;
            int sum = Add(a, b);
            Console.WriteLine("1 + 2 = " + sum);
            Console.WriteLine("Fib(10) = " + Fib(10));
            Console.WriteLine("Hello, QFrame!");
        }
    }
}