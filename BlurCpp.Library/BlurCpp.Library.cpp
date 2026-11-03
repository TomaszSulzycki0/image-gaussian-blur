#include "pch.h"
#include "BlurCpp.Library.h"

BOOL __cdecl Process(
	const unsigned char* src,
	unsigned char* result,
	int width,
	int height,
	int index_start,
	int index_end)
{
	if (src == nullptr || result == nullptr || width <= 0 || height <= 0)
	{
		return FALSE;
	}

	const size_t byteCount = static_cast<size_t>(width) * static_cast<size_t>(height) * 4;
	for (size_t i = index_start; i < index_end; i += 4)
	{
		result[i] = static_cast<unsigned char>(255 - src[i]);
		result[i + 1] = static_cast<unsigned char>(255 - src[i + 1]);
		result[i + 2] = static_cast<unsigned char>(255 - src[i + 2]);
		result[i + 3] = 255;
	}

	return TRUE;
}
