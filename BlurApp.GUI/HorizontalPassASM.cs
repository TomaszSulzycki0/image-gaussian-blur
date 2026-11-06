//////////////////////////////////////////////////////////////////////////////////////
//                                                                                  //
// Autor: Tomasz Sulżycki                                                           //
// Data: 03.11.2026                                                                 //
// Rok: 2026/2027                                                                   //
// Semestr: 5                                                                       //
//                                                                                  //
// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
// Wersja: 1.0                                                                      //
//                                                                                  //
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace BlurApp.GUI
{
    internal class HorizontalPassASM : HorizontalPassGaussianBlurStrategy
    {
        public bool Run(
            [In] byte[] src,
            [Out] byte[] result,
            [In] uint[] kernel,
            int kernel_size,
            int width,
            int height,
            int row_start,
            int row_end)
        {
            return GaussianHorizontalPassASM(src, result, kernel, kernel_size, width, height, row_start, row_end);
        }

        [DllImport("BlurAsm.Library.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "GaussianHorizontalPassASM")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GaussianHorizontalPassASM(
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
