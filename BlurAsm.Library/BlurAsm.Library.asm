;//////////////////////////////////////////////////////////////////////////////////////
;//                                                                                  //
;// Autor: Tomasz Sulżycki                                                           //
;// Data: 03.11.2026                                                                 //
;// Rok: 2026/2027                                                                   //
;// Semestr: 5                                                                       //
;//                                                                                  //
;// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
;// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
;// Wersja: 1.5                                                                      //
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
; The procedure preserves all non-volatile registers used below:
;   RBX, RBP, RSI, RDI, R12, R13, R14, R15
;
; Local stack layout:
;   [RSP+00h] = weighted sum temporary
;   [RSP+08h] = kernel index temporary
;   [RSP+78h] = width
;   [RSP+80h] = height
;   [RSP+88h] = row_start
;   [RSP+90h] = row_end

.data
ALIGN 16
channel_mask DWORD 4 DUP (000000FFh)

.code
GaussianHorizontalPassASM proc

; Save non-volatile registers on the stack.

push rbx
push rbp
push rsi
push rdi
push r12
push r13
push r14
push r15

sub rsp, 40h						; allocate space for temporary variables

; Eight PUSH instructions use 40h bytes and the temporary area uses 10h bytes.
; The original stack arguments are now 50h bytes above the current RSP.

mov r12, rcx						; r12 <- src [ptr]
mov r13, rdx						; r13 <- result [ptr]
mov r14, r8							; r14 <- kernel [ptr]
mov r15d, r9d						; r15d <- kernel_size [int32]
mov ebp, dword ptr [rsp+0A8h]		; ebp <- width [int32]
mov esi, dword ptr [rsp+0B0h]		; esi <- height [int32]
mov edi, dword ptr [rsp+0B8h]		; edi <- row_start [int32]
mov ebx, dword ptr [rsp+0C0h]		; ebx <- row_end [int32]

; Validate the arguments.
cmp r15d, 1							
jl invalid_arguments
test r15d, 1						
jz invalid_arguments
cmp ebp, 1
jl invalid_arguments
cmp esi, 1
jl invalid_arguments
cmp edi, 0
jl invalid_arguments
cmp ebx, 0
jle invalid_arguments
cmp ebx, esi
jg invalid_arguments
cmp edi, ebx
jge invalid_arguments

mov eax, r15d						; eax <- kernel_size
dec eax								; eax <- kernel_size - 1
shr eax, 1							; eax <- (kernel_size - 1) / 2
mov r8d, eax						; r8d <- (kernel_size - 1) / 2 = kernel_center

xor eax, eax						; eax <- 0
xor ecx, ecx						; ecx <- 0

;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;

kernel_weight_sum_loop:				; Calculate the full kernel weight sum.
cmp ecx, r15d						; if ecx >= kernel_size
jge kernel_weight_sum_done			; jump to loop end
add eax, dword ptr [r14+rcx*4]		; eax += kernel[ecx]
inc ecx								; ecx += 1
jmp kernel_weight_sum_loop			; jump to loop start

kernel_weight_sum_done:				; Height is no longer needed after validation, so reuse ESI.
mov esi, eax						; esi <- kernel_sum_baseline

;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;

row_loop:							; Process each row assigned to this thread.
cmp edi, ebx						; if row_start >= row_end
jge pass_succeeded					; jump to function end

mov eax, edi						; eax <- row_start
imul eax, ebp						; eax <- row_start * width
shl eax, 2							; eax <- 4 * (row_start * width)
mov r9d, eax						; r9d <- 4 * (row_start * width) = row_offset

xor r10d, r10d						; r10d <- 0 = x

;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;LEFT_EDGE;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;

left_edge_loop:						; Process pixels whose kernel reaches before the image.
cmp r10d, r8d						; if x >= kernel_center
jge main_image_loop					; jump to next pixel loop

xor r11d, r11d						; r11d <- 0 = channel_index

channel_loop_left:					; Process the red, green and blue channels.
cmp r11d, 3							; if channel_index >= 3
jge copy_alpha_left					; jump to copy alpha 

mov qword ptr [rsp], 0				; weighted sum <- 0
xor edx, edx						; effective kernel weight <- 0
mov dword ptr [rsp+8], 0			; kernel index k <- 0

kernel_loop_left:					; Accumulate valid neighbours for the current channel.
mov ecx, dword ptr [rsp+8]			; ecx <- k
cmp ecx, r15d						; if ecx >= kernel_size
jge store_channel_left				; jump to store channel

mov eax, ecx						; eax <- k
sub eax, r8d						; eax <- k - kernel_center 
add eax, r10d						; eax <- k - kernel_center + x = neighbor_x 
cmp eax, 0							; if neighbor_x < 0
jl next_kernel_left					; skip this kernel element

mov r8d, dword ptr [r14+rcx*4]		; r8d <- kernel[k]
add rdx, r8							; effective weight += kernel[k]
mov ecx, eax						; ecx <- neighbor_x
shl ecx, 2							; ecx <- 4 * neighbor_x
add ecx, r9d						; ecx <- 4 * neighbor_x + row_offset
add ecx, r11d						; ecx <- 4 * neighbor_x + row_offset + channel_index = neigbor_index
movzx eax, byte ptr [r12+rcx]		; eax <- src[neigbor_index]
imul rax, r8						; src[neigbor_index] *= kernel weight
add qword ptr [rsp], rax			; weighted sum += src[neigbor_index] * kernel weight

next_kernel_left:					; Prepare for next kernel value
mov r8d, r15d						; r8d <- kernel_size
dec r8d								; r8d <- kernel_size - 1
shr r8d, 1							; r8d <- (kernel_size - 1) / 2 = kernel_center
inc dword ptr [rsp+8]				; k += 1
jmp kernel_loop_left				; jump to kernel loop

store_channel_left:					; Store the normalized channel value.
mov rax, qword ptr [rsp]			; rax <- sum
mov r8, rdx							; r8 <- kernel weight sum
xor edx, edx						; edx <- 0
div r8								; eax /= kernel weight sum
mov r8d, r15d						; r8d <- kernel_size
dec r8d								; r8d <- kernel_size - 1
shr r8d, 1							; r8d <- (kernel_size - 1) / 2 = kernel_center
mov ecx, r10d						; ecx <- x
shl ecx, 2							; ecx <- x * 4	
add ecx, r9d						; ecx <- x * 4 + row_offset
add ecx, r11d						; ecx <- x * 4 + row_offset + channel_index
mov byte ptr [r13+rcx], al			; result[x * 4 + row_offset + channel_index] = al
inc r11d							; channel_index += 1
jmp channel_loop_left				; process next channel

copy_alpha_left:					; Copy alpha channel
mov ecx, r10d						; ecx <- x
shl ecx, 2							; ecx <- x * 4
add ecx, r9d						; ecx <- x * 4 + row_offset = pixel offset
add ecx, 3							; ecx <- alpha offset
mov al, byte ptr [r12+rcx]			; al <- source alpha
mov byte ptr [r13+rcx], al			; result alpha <- source alpha
inc r10d							; x += 1
jmp left_edge_loop					; process next pixel

;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;MAIN_SIMD_LOOP;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;

main_image_loop:                    ; Process pixels in the center of the image, four at a time using SIMD
mov eax, ebp                        ; eax <- width
sub eax, r8d                        ; eax <- width - kernel_center
cmp eax, 4                          ; if width - kernel_center < 4
jb right_edge_loop                  ; fewer than four pixels in main area - jump to tail

sub eax, 4                          ; eax <- width - kernel_center - 4 = last valid SIMD starting x

cmp r10d, eax                       ; if x > width - kernel_center - 4
ja right_edge_loop                 ; not enough pixels for SIMD - jump to tail

xor r11d, r11d                      ; channel_index = 0

channel_loop_main:                  ; For every channel
cmp r11d, 3                         ; if channel_index >= 3
jge copy_alpha_main                 ; jump to copy alpha

; XMM4 represents four 32-bit accumulators - one for each pixel
pxor xmm4, xmm4                     ; xmm4 <- 0
mov dword ptr [rsp+8], 0            ; k <- 0

kernel_loop_main:                   ; For every value in the kernel
mov ecx, dword ptr [rsp+8]          ; ecx <- k
cmp ecx, r15d                       ; if k >= kernel_size
jge store_channel_main              ; jump to store channel

mov eax, ecx                        ; eax <- k
sub eax, r8d                        ; eax <- k - kernel_center
add eax, r10d                       ; eax <- k - kernel_center + x = neighbor_x
shl eax, 2                          ; rax <- neighbor_x * 4
add eax, r9d                        ; rax <- neighbor_x * 4 + row_offset = neigbor_index

movdqu xmm0, xmmword ptr [r12+rax]  ; load four pixels
    
; extract channel
cmp r11d, 0                         ; if channel_index == 0
je extract_channel_done             ; dont shift and jump to extraction done

cmp r11d, 1                         ; if channel_index == 1
je extract_second_channel_main      ; jump to extract second channel

psrld xmm0, 16                      ; else: shift by 16
jmp extract_channel_done            ; jump to extraction done

extract_second_channel_main:
psrld xmm0, 8                       ; shift every packed pixel by 8 to get the second channel

extract_channel_done:               ; keep only the lowest byte of each DWORD
pand xmm0, xmmword ptr [channel_mask]

; load kernel weight and set it to all four DWORD lanes.
mov ecx, dword ptr [rsp+8]          ; ecx <- k
mov eax, dword ptr [r14+rcx*4]      ; eax <- kernel[k]

movd xmm5, eax                      ; xmm5 <- kernel[k]
pshufd xmm5, xmm5, 0                ; set every packed dword to kernel[k]
pmulld xmm0, xmm5                   ; multiply four pixels color values by the kernel weight
paddd xmm4, xmm0                    ; accumulate the four independent pixel sums
    
inc dword ptr [rsp+8]               ; k += 1
jmp kernel_loop_main                ; next kernel element

store_channel_main:
movdqu xmmword ptr [rsp+10h], xmm4  ; save sums

mov ecx, r10d                       ; ecx <- x
shl rcx, 2                          ; ecx <- x * 4
add rcx, r9                         ; ecx <- x * 4 + row_offset
add rcx, r13                        ; ecx <- x * 4 + row_offset + result
add rcx, r11                        ; ecx <- x * 4 + row_offset + result + channel_index = destination address

mov qword ptr [rsp+20h], rcx        ; save address on stack

mov eax, dword ptr [rsp+10h]        ; eax <- pixel 0
xor edx, edx                        ; edx <- 0
div rsi                             ; eax /= kernel weight sum
mov rcx, qword ptr [rsp+20h]        ; rcx <- destination address
mov byte ptr [rcx], al              ; result[destination address pixel 0] = al

mov eax, dword ptr [rsp+14h]        ; eax <- pixel 1
xor edx, edx                        ; edx <- 0
div rsi                             ; eax /= kernel weight sum
mov rcx, qword ptr [rsp+20h]        ; rcx <- destination address
mov byte ptr [rcx+4], al            ; result[destination address pixel 1] = al

mov eax, dword ptr [rsp+18h]        ; eax <- pixel 2
xor edx, edx                        ; edx <- 0
div rsi                             ; eax /= kernel weight sum
mov rcx, qword ptr [rsp+20h]        ; rcx <- destination address
mov byte ptr [rcx+8], al            ; result[destination address pixel 2] = al

mov eax, dword ptr [rsp+1Ch]        ; eax <- pixel 3
xor edx, edx                        ; edx <- 0
div rsi                             ; eax /= kernel weight sum
mov rcx, qword ptr [rsp+20h]        ; rcx <- destination address
mov byte ptr [rcx+12], al           ; result[destination address pixel 3] = al

inc r11d                            ; channel_index += 1
jmp channel_loop_main               ; jump to channel loop

copy_alpha_main:
mov ecx, r10d                       ; ecx <- x
shl rcx, 2                          ; ecx <- x * 4
add rcx, r9                         ; ecx <- x * 4 + row_offset

mov al, byte ptr [r12+rcx+3]        ; al <- pixel 0 source alpha
mov byte ptr [r13+rcx+3], al        ; result <- al

mov al, byte ptr [r12+rcx+7]        ; al <- pixel 1 source alpha
mov byte ptr [r13+rcx+7], al        ; result <- al

mov al, byte ptr [r12+rcx+11]       ; al <- pixel 2 source alpha
mov byte ptr [r13+rcx+11], al       ; result <- al

mov al, byte ptr [r12+rcx+15]       ; al <- pixel 3 source alpha
mov byte ptr [r13+rcx+15], al       ; result <- al

add r10d, 4                         ; x += 4
jmp main_image_loop                 ; jump to main loop

;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;RIGHT_EDGE;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;

right_edge_loop:					; Process pixels whose kernel reaches past the image.
cmp r10d, ebp						; compare x with width
jge next_row						; move to next row when complete
xor r11d, r11d						; channel_index <- 0

channel_loop_right:					; Process the red, green and blue channels.
cmp r11d, 3							; compare channel_index with 3
jge copy_alpha_right				; copy alpha after RGB channels
mov qword ptr [rsp], 0				; weighted sum <- 0
xor edx, edx						; effective kernel weight <- 0
mov dword ptr [rsp+8], 0			; kernel index k <- 0

kernel_loop_right:					; accumulate valid kernel values
mov ecx, dword ptr [rsp+8]			; ecx <- k
cmp ecx, r15d						; compare k with kernel_size
jge store_channel_right				; store after all kernel values
mov eax, ecx						; eax <- k
sub eax, r8d						; eax <- k - kernel_center
add eax, r10d						; eax <- neighbor_x
cmp eax, ebp						; if neighbor_x >= width
jge next_kernel_right				; skip this kernel element
mov r8d, dword ptr [r14+rcx*4]		; r8d <- kernel[k]
add rdx, r8							; effective weight += kernel[k]
mov ecx, eax						; ecx <- neighbor_x
shl ecx, 2							; ecx <- neighbor_x * 4
add ecx, r9d						; ecx <- pixel offset
add ecx, r11d						; ecx <- channel offset
movzx eax, byte ptr [r12+rcx]		; eax <- source pixel channel
imul rax, r8						; source channel * kernel weight
add qword ptr [rsp], rax			; weighted sum += product

next_kernel_right:					; Prepare for next kernel value.
mov r8d, r15d						; restore kernel_size in r8d
dec r8d								; r8d <- kernel_size - 1
shr r8d, 1							; r8d <- kernel_center
inc dword ptr [rsp+8]				; k += 1
jmp kernel_loop_right				; repeat kernel loop

store_channel_right:				; Store the normalized channel value.
mov rax, qword ptr [rsp]			; rax <- weighted sum
mov r8, rdx							; r8 <- effective kernel weight
xor edx, edx						; clear high dividend half
div r8								; rax <- weighted sum / effective weight
mov r8d, r15d						; restore kernel_size in r8d
dec r8d								; r8d <- kernel_size - 1
shr r8d, 1							; r8d <- kernel_center
mov ecx, r10d						; ecx <- x
shl ecx, 2							; ecx <- x * 4
add ecx, r9d						; ecx <- pixel offset
add ecx, r11d						; ecx <- channel offset
mov byte ptr [r13+rcx], al			; store normalized channel
inc r11d							; channel_index += 1
jmp channel_loop_right				; process next channel

copy_alpha_right:					; Alpha is copied without filtering.
mov ecx, r10d						; ecx <- x
shl ecx, 2							; ecx <- x * 4
add ecx, r9d						; ecx <- pixel offset
add ecx, 3							; ecx <- alpha offset
mov al, byte ptr [r12+rcx]			; al <- source alpha
mov byte ptr [r13+rcx], al			; result alpha <- source alpha
inc r10d							; x += 1
jmp right_edge_loop					; process next pixel

;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;;

next_row:							; Move to the next row.
inc edi								; row_start += 1
jmp row_loop						; process next row

pass_succeeded:						; Return TRUE after processing all rows.
mov eax, 1							; return value <- TRUE
jmp restore_registers				; restore registers and return

invalid_arguments:					; Return FALSE for invalid input.
xor eax, eax						; return value <- FALSE

restore_registers:					; Restore register state
add rsp, 40h
pop r15
pop r14
pop r13
pop r12
pop rdi
pop rsi
pop rbp
pop rbx
ret

GaussianHorizontalPassASM endp
end