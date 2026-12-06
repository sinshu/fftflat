using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace FftFlat
{
    /// <summary>
    /// Provides real Fourier transform.
    /// </summary>
    public sealed class RealFourierTransform
    {
        private readonly int length;
        private readonly int[] bitReversal;
        private readonly double[] trigTable;
        private readonly double inverseScaling;

        /// <summary>
        /// Initializes a new instance of the <see cref="RealFourierTransform"/> class with the specified length.
        /// </summary>
        /// <param name="length">
        /// The length of the FFT.
        /// </param>
        /// <remarks>
        /// The FFT length must be even and a power of two.
        /// </remarks>
        public RealFourierTransform(int length)
        {
            if (length < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(length), $"The FFT length must be greater than or equal to two, but was '{length}'.");
            }

            if (length % 2 != 0)
            {
                throw new ArgumentException($"The FFT length must be even, but was '{length}'.", nameof(length));
            }

            if ((length & (length - 1)) != 0)
            {
                throw new ArgumentException($"The FFT length must be a power of two, but was '{length}'.", nameof(length));
            }

            this.length = length;
            this.bitReversal = new int[3 + (int)(Math.Sqrt(length) + 0.001)];
            this.trigTable = new double[length / 2];
            this.inverseScaling = 2.0 / length;
        }

        /// <summary>
        /// Performs forward real FFT in-place.
        /// </summary>
        /// <param name="samples">
        /// The samples to be transformed.
        /// </param>
        /// <returns>
        /// A <see cref="Span{T}"/> of <see cref="Complex"/> representing the transformed spectrum in-place.
        /// This view can be used when performing an inverse transform.
        /// </returns>
        /// <remarks>
        /// The length of <paramref name="samples"/> must be <c>Length + 2</c>.
        /// The last two elements of <paramref name="samples"/> are used to store the Nyquist frequency component after the forward transform.
        /// These two elements are ignored in the forward transform.
        /// </remarks>
        public unsafe Span<Complex> Forward(Span<double> samples)
        {
            if (samples.Length != length + 2)
            {
                throw new ArgumentException($"The length of 'samples' must be 'Length + 2 = {length + 2}', but was '{samples.Length}'.", nameof(samples));
            }

            fixed (double* a = samples)
            fixed (int* ip = bitReversal)
            fixed (double* w = trigTable)
            {
                fftsg.rdft(length, 1, a, ip, w);

                // Ooura's implementation stores the component of the Nyquist frequency in a[1].
                a[length] = a[1];
                a[length + 1] = 0;
                a[1] = 0;

                // To match with Math.NET, the sign of the imaginary part is inverted.
                for (var i = 1; i < length; i += 2)
                {
                    a[i] = -a[i];
                }
            }

            return MemoryMarshal.Cast<double, Complex>(samples);
        }

        /// <summary>
        /// Performs inverse real FFT in-place.
        /// </summary>
        /// <param name="spectrum">
        /// The spectrum to be transformed.
        /// </param>
        /// <returns>
        /// A <see cref="Span{T}"/> of <see cref="double"/> representing the reconstructed samples in-place.
        /// The length of this view is <c>Length + 2</c>, and the last two elements are cleared to zero.
        /// </returns>
        /// <remarks>
        /// The length of <paramref name="spectrum"/> must be <c>Length / 2 + 1</c>.
        /// </remarks>
        public unsafe Span<double> Inverse(Span<Complex> spectrum)
        {
            if (spectrum.Length != length / 2 + 1)
            {
                throw new ArgumentException($"The length of 'spectrum' must be 'Length / 2 + 1 = {length / 2 + 1}', but was '{spectrum.Length}'.", nameof(spectrum));
            }

            fixed (Complex* ptr = spectrum)
            fixed (int* ip = bitReversal)
            fixed (double* w = trigTable)
            {
                var a = (double*)ptr;

                // To match with Math.NET, the sign of the imaginary part is inverted.
                for (var i = 1; i < length; i += 2)
                {
                    a[i] = -a[i];
                }

                // Ooura's implementation stores the component of the Nyquist frequency in a[1].
                a[1] = a[length];
                a[length] = 0;
                a[length + 1] = 0;

                fftsg.rdft(length, -1, a, ip, w);
            }

            var samples = MemoryMarshal.Cast<Complex, double>(spectrum);
            ArrayMath.MultiplyInplace(samples.Slice(0, length), inverseScaling);
            return samples;
        }

        /// <summary>
        /// Gets the length of the FFT.
        /// </summary>
        public int Length => length;
    }
}
