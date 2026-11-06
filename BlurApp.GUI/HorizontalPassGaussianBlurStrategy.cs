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
    internal interface HorizontalPassGaussianBlurStrategy
    {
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
