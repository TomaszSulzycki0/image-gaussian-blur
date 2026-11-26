//////////////////////////////////////////////////////////////////////////////////////
//                                                                                  //
// Autor: Tomasz Sulżycki                                                           //
// Data: 03.11.2026                                                                 //
// Rok: 2026/2027                                                                   //
// Semestr: 5                                                                       //
//                                                                                  //
// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
// Wersja: 1.1                                                                      //
//                                                                                  //
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace BlurApp.GUI
{
    internal interface HorizontalPassGaussianBlurStrategy
    {
        /// <summary>
        /// Method used for performing a single pass of the bluring algorithm.
        /// </summary>
        /// <param name="src"> The input array of bytes (pixels).</param>
        /// <param name="result"> The output array of bytes (pixels).</param>
        /// <param name="kernel"> The kernel aa a 1D array of uints.</param>
        /// <param name="kernel_size"> The size of the kernel array. Positive number.</param>
        /// <param name="width"> The width of the input image. Positive number.</param>
        /// <param name="height"> The height of the input image. Positive number.</param>
        /// <param name="row_start"> The index of the row where the algorithm should start. Positive number. </param>
        /// <param name="row_end"> The index of the row where the algorithm should end. Should be greater than row_start.</param>
        /// <returns></returns>
        bool Run(
            [In] byte[] src,
            [Out] byte[] result,
            [In] uint[] kernel,
            int kernel_size,
            int width,
            int height,
            int row_start,
            int row_end);
    }
}
