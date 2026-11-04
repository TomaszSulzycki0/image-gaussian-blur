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
#pragma once

#include <windows.h>

#ifdef __cplusplus
extern "C" {
#endif

__declspec(dllexport) BOOL __cdecl GaussianHorizontalPass(
	const unsigned char* src,
	unsigned char* result,
	const unsigned int* kernel,
	unsigned int kernel_weight_sum,
	int kernel_size,
	int width,
	int height,
	int index_start,
	int index_end);

#ifdef __cplusplus
}
#endif
