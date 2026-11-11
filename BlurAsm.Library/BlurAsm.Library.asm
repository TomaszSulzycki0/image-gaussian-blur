;//////////////////////////////////////////////////////////////////////////////////////
;//                                                                                  //
;// Autor: Tomasz Sulżycki                                                           //
;// Data: 03.11.2026                                                                 //
;// Rok: 2026/2027                                                                   //
;// Semestr: 5                                                                       //
;//                                                                                  //
;// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
;// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
;// Wersja: 1.3                                                                      //
;//                                                                                  //
;//////////////////////////////////////////////////////////////////////////////////////

; Windows x64 argument passing convention:
;   RCX = src
;   RDX = result
;   R8  = kernel
;   R9D = kernel_size
;   [RSP+28h] = width
;   [RSP+30h] = height
;   [RSP+38h] = row_start
;   [RSP+40h] = row_end
;
; Local stack layout after allocating 80h bytes:
;
;	Arguments:
;   +00h src, 
;	+08h result
;	+10h kernel
;   +18h kernel_size
;	+20h width
;	+24h height
;   +28h row_start 
;	+2Ch row_end 
;
;	Local variables:
;	+30h x 
;	+34h channel
;   +38h k
;	+40h sum 
;	+48h kernel_weight_sum
;   +50h kernel_center
;	+54h row_offset
;	+58h pixel_index
;	+60h kernel_weight_sum_baseline

.code
GaussianHorizontalPassASM proc

; Allocate 80h bytes of stack space for local variables
; When reading arguments from the stack, we have to include the 80h offset to access the correct values.
sub rsp, 80h

mov qword ptr [rsp+00h], rcx       ; src
mov qword ptr [rsp+08h], rdx       ; result
mov qword ptr [rsp+10h], r8        ; kernel
mov dword ptr [rsp+18h], r9d       ; kernel_size

mov eax, dword ptr [rsp+0A8h]      ; width
mov dword ptr [rsp+20h], eax

mov eax, dword ptr [rsp+0B0h]      ; height
mov dword ptr [rsp+24h], eax

mov eax, dword ptr [rsp+0B8h]      ; row_start
mov dword ptr [rsp+28h], eax

mov eax, dword ptr [rsp+0C0h]      ; row_end
mov dword ptr [rsp+2Ch], eax

; Validate the arguments.
cmp dword ptr [rsp+18h], 1
jl invalid_arguments
test byte ptr [rsp+18h], 1
jz invalid_arguments
cmp dword ptr [rsp+20h], 1
jl invalid_arguments
cmp dword ptr [rsp+24h], 1
jl invalid_arguments
cmp dword ptr [rsp+28h], 0
jl invalid_arguments
cmp dword ptr [rsp+2Ch], 0
jle invalid_arguments
mov eax, dword ptr [rsp+2Ch]
cmp eax, dword ptr [rsp+24h]
jg invalid_arguments
mov eax, dword ptr [rsp+28h]
cmp eax, dword ptr [rsp+2Ch]
jge invalid_arguments

mov eax, dword ptr [rsp+18h]				; eax <- kernel_size
dec eax										; eax <- kernel_size - 1
shr eax, 1									; eax <- (kernel_size - 1) / 2
mov dword ptr [rsp+50h], eax				; save kernel_center on the stack

xor eax, eax								; acumulator for sum
xor ecx, ecx								; counter for kernel_weight_sum
mov rdx, qword ptr [rsp+10h]				; kernel address

kernel_weight_sum_loop:						; for each value in kernel
cmp ecx, dword ptr [rsp+18h]				; if ecx >= kernel_size exit the loop
jge kernel_weight_sum_done
add eax, dword ptr [rdx+rcx*4]				; sum += kernel[ecx]
inc ecx										; increment the counter
jmp kernel_weight_sum_loop

kernel_weight_sum_done:
mov qword ptr [rsp+60h], rax				; save kernel_weight_sum_baseline on the stack

row_loop:									; for each row assigned to this thread
mov eax, dword ptr [rsp+28h]				; eax <- row_start
cmp eax, dword ptr [rsp+2Ch]				; set row_start >= row_end flag
jge pass_succeeded							; if row_start >= row_end exit the loop

											; (eax has row_start)
imul eax, dword ptr [rsp+20h]				; eax <- row_start * width
shl eax, 2									; eax <- row_start * width * 4 
mov dword ptr [rsp+54h], eax				; save row_offset (row_start * width * 4) on the stack

mov dword ptr [rsp+30h], 0					; save x (pixel number) on the stack

left_edge_loop:								; for each pixel in left edge region
mov eax, dword ptr [rsp+30h]				; eax <- x (pixel number)
cmp eax, dword ptr [rsp+50h]				; set x >= kernel_center flag
jge main_image_loop							; if x >= kernel_center exit the loop

											; (eax has x)
shl eax, 2									; eax <- x * 4 
add eax, dword ptr [rsp+54h]				; eax <- row_offset + (x * 4) = pixel_index (the acctual address of the pixel)
mov dword ptr [rsp+58h], eax				; save pixel_index on the stack

mov dword ptr [rsp+34h], 0					; save channel number on the stack

channel_loop:								; for each channel
mov eax, dword ptr [rsp+34h]				; eax <- channel number
cmp eax, 3									; set channel >= 3 flag
jge copy_alpha								; if channel >= 3 exit the loop

xor eax, eax								; create 0
mov qword ptr [rsp+40h], rax				; clear sum
mov qword ptr [rsp+48h], rax				; clear kernel_weight_sum

mov dword ptr [rsp+38h], 0					; save kernel index k on the stack

kernel_loop:								; for each value in kernel
mov eax, dword ptr [rsp+38h]				; eax <- k
cmp eax, dword ptr [rsp+18h]				; set k >= kernel_size flag
jge store_channel							; if k >= kernel_size exit the loop

											; (eax has k)
sub eax, dword ptr [rsp+50h]				; eax <- k - kernel_center	
add eax, dword ptr [rsp+30h]				; eax <- k - kernel_center + x = neighbor_x

cmp eax, 0									; set neighbor_x < 0 flag
jl next_kernel								; if neighbor_x < 0 exit the loop

mov r8, qword ptr [rsp+10h]					; r8 <- kernel
mov ecx, dword ptr [rsp+38h]				; ecx <- k
mov edx, dword ptr [r8+rcx*4]				; rdx <- kernel[k]
add qword ptr [rsp+48h], rdx				; kernel_weight_sum += kernel[k]

											; (eax has neighbor_x)
mov ecx, eax								; ecx <- neighbor_x
shl ecx, 2									; ecx <- neighbor_x * 4
add ecx, dword ptr [rsp+54h]				; ecx <- row_offset + (neighbor_x * 4) = neighbor_pixel_index
add ecx, dword ptr [rsp+34h]				; ecx <- neighbor_pixel_index + channel
mov rax, qword ptr [rsp+00h]				; rax <- src
movzx eax, byte ptr [rax+rcx]				; eax <- src[neighbor_pixel_index + channel]
											; (rdx has kernel[k])
imul rax, rdx								; rax <- src[neighbor_pixel_index + channel] * kernel[k]
add qword ptr [rsp+40h], rax				; sum += src[neighbor_pixel_index + channel] * kernel[k]

next_kernel:								; next value in kernel
inc dword ptr [rsp+38h]						; increment k
jmp kernel_loop								; go to next value in kernel

store_channel:								; store the result for the current channel
mov rax, qword ptr [rsp+40h]				; rax <- sum
xor edx, edx								; clear edx for division
div qword ptr [rsp+48h]						; divide sum by kernel_weight_sum
mov ecx, dword ptr [rsp+58h]				; ecx <- pixel_index
add ecx, dword ptr [rsp+34h]				; ecx <- pixel_index + channel
mov r8, qword ptr [rsp+08h]					; r8 <- result
mov byte ptr [r8+rcx], al					; store the result in result[pixel_index + channel]

inc dword ptr [rsp+34h]						; increment channel
jmp channel_loop							; go to next channel

copy_alpha:									; copy the alpha channel from src to result
mov ecx, dword ptr [rsp+58h]				; ecx <- pixel_index
add ecx, 3									; ecx <- pixel_index + 3 (alpha channel)
mov r8, qword ptr [rsp+08h]					; r8 <- result
mov r9, qword ptr [rsp+00h]					; r9 <- src
mov al, byte ptr [r9+rcx]					; al <- src[pixel_index + 3] (alpha channel)
mov byte ptr [r8+rcx], al					; store the alpha channel in result[pixel_index + 3]

inc dword ptr [rsp+30h]						; increment x (pixel number)
jmp left_edge_loop							; go to next pixel in the row

main_image_loop:							; for each pixel in the main region
mov eax, dword ptr [rsp+50h]				; eax <- kernel_center
mov ecx, dword ptr [rsp+20h]				; ecx <- width
sub ecx, eax								; ecx <- width - kernel_center
mov eax, dword ptr [rsp+30h]				; eax <- x		
cmp eax, ecx								; if x >= width - kernel_center
jge right_edge_loop

											; (eax has x)
shl eax, 2									; eax <- x * 4 
add eax, dword ptr [rsp+54h]				; eax <- row_offset + (x * 4) = pixel_index (the acctual address of the pixel)
mov dword ptr [rsp+58h], eax				; save pixel_index on the stack

mov dword ptr [rsp+34h], 0					; save channel number on the stack

channel_loop_main:							; for each channel
mov eax, dword ptr [rsp+34h]				; eax <- channel number
cmp eax, 3									; set channel >= 3 flag
jge copy_alpha_main							; if channel >= 3 exit the loop

xor eax, eax								; create 0
mov qword ptr [rsp+40h], rax				; clear sum

mov dword ptr [rsp+38h], 0					; save kernel index k on the stack

kernel_loop_main:							; for each value in kernel
mov eax, dword ptr [rsp+38h]				; eax <- k
cmp eax, dword ptr [rsp+18h]				; set k >= kernel_size flag
jge store_channel_main						; if k >= kernel_size exit the loop

											; (eax has k)
sub eax, dword ptr [rsp+50h]				; eax <- k - kernel_center	
add eax, dword ptr [rsp+30h]				; eax <- k - kernel_center + x = neighbor_x

mov r8, qword ptr [rsp+10h]					; r8 <- kernel
mov ecx, dword ptr [rsp+38h]				; ecx <- k
mov edx, dword ptr [r8+rcx*4]				; rdx <- kernel[k]

											; (eax has neighbor_x)
mov ecx, eax								; ecx <- neighbor_x
shl ecx, 2									; ecx <- neighbor_x * 4
add ecx, dword ptr [rsp+54h]				; ecx <- row_offset + (neighbor_x * 4) = neighbor_pixel_index
add ecx, dword ptr [rsp+34h]				; ecx <- neighbor_pixel_index + channel
mov rax, qword ptr [rsp+00h]				; rax <- src
movzx eax, byte ptr [rax+rcx]				; eax <- src[neighbor_pixel_index + channel]
											; (rdx has kernel[k])
imul rax, rdx								; rax <- src[neighbor_pixel_index + channel] * kernel[k]
add qword ptr [rsp+40h], rax				; sum += src[neighbor_pixel_index + channel] * kernel[k]

inc dword ptr [rsp+38h]						; increment k
jmp kernel_loop_main						; go to next value in kernel

store_channel_main:							; store the result for the current channel
mov rax, qword ptr [rsp+40h]				; rax <- sum
xor edx, edx								; clear edx for division
div qword ptr [rsp+60h]						; divide sum by kernel_weight_sum_baseline
mov ecx, dword ptr [rsp+58h]				; ecx <- pixel_index
add ecx, dword ptr [rsp+34h]				; ecx <- pixel_index + channel
mov r8, qword ptr [rsp+08h]					; r8 <- result
mov byte ptr [r8+rcx], al					; store the result in result[pixel_index + channel]

inc dword ptr [rsp+34h]						; increment channel
jmp channel_loop_main						; go to next channel

copy_alpha_main:							; copy the alpha channel from src to result
mov ecx, dword ptr [rsp+58h]				; ecx <- pixel_index
add ecx, 3									; ecx <- pixel_index + 3 (alpha channel)
mov r8, qword ptr [rsp+08h]					; r8 <- result
mov r9, qword ptr [rsp+00h]					; r9 <- src
mov al, byte ptr [r9+rcx]					; al <- src[pixel_index + 3] (alpha channel)
mov byte ptr [r8+rcx], al					; store the alpha channel in result[pixel_index + 3]

inc dword ptr [rsp+30h]						; increment x (pixel number)
jmp main_image_loop							; go to next pixel in the row

right_edge_loop:							; for each pixel in right edge region
mov eax, dword ptr [rsp+30h]				; eax <- x (pixel number)
cmp eax, dword ptr [rsp+20h]				; set x >= width flag
jge next_row								; if x >= width exit the loop

											; (eax has x)
shl eax, 2									; eax <- x * 4 
add eax, dword ptr [rsp+54h]				; eax <- row_offset + (x * 4) = pixel_index (the acctual address of the pixel)
mov dword ptr [rsp+58h], eax				; save pixel_index on the stack

mov dword ptr [rsp+34h], 0					; save channel number on the stack

channel_loop_right:							; for each channel
mov eax, dword ptr [rsp+34h]				; eax <- channel number
cmp eax, 3									; set channel >= 3 flag
jge copy_alpha_right						; if channel >= 3 exit the loop

xor eax, eax								; create 0
mov qword ptr [rsp+40h], rax				; clear sum
mov qword ptr [rsp+48h], rax				; clear kernel_weight_sum

mov dword ptr [rsp+38h], 0					; save kernel index k on the stack

kernel_loop_right:							; for each value in kernel
mov eax, dword ptr [rsp+38h]				; eax <- k
cmp eax, dword ptr [rsp+18h]				; set k >= kernel_size flag
jge store_channel_right						; if k >= kernel_size exit the loop

											; (eax has k)
sub eax, dword ptr [rsp+50h]				; eax <- k - kernel_center	
add eax, dword ptr [rsp+30h]				; eax <- k - kernel_center + x = neighbor_x

cmp eax, dword ptr [rsp+20h]				; set neighbor_x >= width flag
jge next_kernel_right						; if neighbor_x >= width exit the loop

mov r8, qword ptr [rsp+10h]					; r8 <- kernel
mov ecx, dword ptr [rsp+38h]				; ecx <- k
mov edx, dword ptr [r8+rcx*4]				; rdx <- kernel[k]
add qword ptr [rsp+48h], rdx				; kernel_weight_sum += kernel[k]

											; (eax has neighbor_x)
mov ecx, eax								; ecx <- neighbor_x
shl ecx, 2									; ecx <- neighbor_x * 4
add ecx, dword ptr [rsp+54h]				; ecx <- row_offset + (neighbor_x * 4) = neighbor_pixel_index
add ecx, dword ptr [rsp+34h]				; ecx <- neighbor_pixel_index + channel
mov rax, qword ptr [rsp+00h]				; rax <- src
movzx eax, byte ptr [rax+rcx]				; eax <- src[neighbor_pixel_index + channel]
											; (rdx has kernel[k])
imul rax, rdx								; rax <- src[neighbor_pixel_index + channel] * kernel[k]
add qword ptr [rsp+40h], rax				; sum += src[neighbor_pixel_index + channel] * kernel[k]

next_kernel_right:							; next value in kernel
inc dword ptr [rsp+38h]						; increment k
jmp kernel_loop_right						; go to next value in kernel

store_channel_right:						; store the result for the current channel
mov rax, qword ptr [rsp+40h]				; rax <- sum
xor edx, edx								; clear edx for division
div qword ptr [rsp+48h]						; divide sum by kernel_weight_sum
mov ecx, dword ptr [rsp+58h]				; ecx <- pixel_index
add ecx, dword ptr [rsp+34h]				; ecx <- pixel_index + channel
mov r8, qword ptr [rsp+08h]					; r8 <- result
mov byte ptr [r8+rcx], al					; store the result in result[pixel_index + channel]

inc dword ptr [rsp+34h]						; increment channel
jmp channel_loop_right						; go to next channel

copy_alpha_right:							; copy the alpha channel from src to result
mov ecx, dword ptr [rsp+58h]				; ecx <- pixel_index
add ecx, 3									; ecx <- pixel_index + 3 (alpha channel)
mov r8, qword ptr [rsp+08h]					; r8 <- result
mov r9, qword ptr [rsp+00h]					; r9 <- src
mov al, byte ptr [r9+rcx]					; al <- src[pixel_index + 3] (alpha channel)
mov byte ptr [r8+rcx], al					; store the alpha channel in result[pixel_index + 3]

inc dword ptr [rsp+30h]						; increment x (pixel number)
jmp right_edge_loop							; go to next pixel in the row

next_row:									; next row
inc dword ptr [rsp+28h]						; increment row_start
jmp row_loop								; go to next row

pass_succeeded:								; when completed successfully
add rsp, 80h
mov eax, 1
ret

invalid_arguments:							; when failed
add rsp, 80h
xor eax, eax
ret

GaussianHorizontalPassASM endp
end