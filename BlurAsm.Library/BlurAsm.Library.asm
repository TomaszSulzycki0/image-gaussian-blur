;//////////////////////////////////////////////////////////////////////////////////////
;//                                                                                  //
;// Autor: Tomasz Sulżycki                                                           //
;// Data: 03.11.2026                                                                 //
;// Rok: 2026/2027                                                                   //
;// Semestr: 5                                                                       //
;//                                                                                  //
;// Temat: Narzędzie do edycji zdjęć za pomocą rozmycia Gaussowskiego                //
;// Opis algorytmu: Implementacja rozmycia Gaussowskiego dla obrazów bitmapowych     //
;// Wersja: 1.1                                                                      //
;//                                                                                  //
;//////////////////////////////////////////////////////////////////////////////////////

.code
GaussianHorizontalPassASM proc

; Windows x64 Argument passing convention:
;   RCX = src
;   RDX = result
;   R8  = kernel
;   R9D = kernel_size
;   [RSP+40] = width
;   [RSP+48] = height
;   [RSP+56] = row_start
;   [RSP+64] = row_end

; Move the arguments into registers
mov r10, rcx
mov r11, rdx
mov r8d, dword ptr [rsp+40]
mov r9d, dword ptr [rsp+48]
mov eax, dword ptr [rsp+56]
mov edx, dword ptr [rsp+64]

; Save row_start and row_end on the stack
sub rsp, 8
mov dword ptr [rsp], eax
mov dword ptr [rsp+4], edx

; Argument checking
test r10, r10				; is src null
jz invalid_arguments
test r11, r11				; is result null
jz invalid_arguments
test r8d, r8d				; is kernel null
jz invalid_arguments
test r8d, r8d				; is kernel_size <= 0
jle invalid_arguments
test r9d, r9d				; is width <= 0
jle invalid_arguments
cmp dword ptr [rsp], 0		; is row_start < 0
jl invalid_arguments
cmp dword ptr [rsp+4], 0	; is row_end < 0
jle invalid_arguments
cmp dword ptr [rsp+4], r9d	; is row_end > height
jg invalid_arguments
mov eax, dword ptr [rsp]	; is row_start >= row_end
cmp eax, dword ptr [rsp+4]
jge invalid_arguments

; Copy the rows from src to result

copy_row:						; Loop to copy rows from src to result

mov ecx, dword ptr [rsp]		; ecx <- row_start
cmp ecx, dword ptr [rsp+4]		; compare row_start with row_end
jge copy_succeeded				; if row_start >= row_end go to copy_succeeded

; Calculate the offset for the current row in src and result into r9d
mov eax, ecx					; eax <- row_start
imul eax, r8d					; eax <- row_start * width
shl eax, 2						; eax <- row_start * width * 4
mov r9d, eax					; r9d <- row_start * width * 4 

; Calculate the pointers for src and result for the current row
; rax will point to the start of the current row in src
; rdx will point to the start of the current row in result
mov rax, r10					; rax <- src
add rax, r9						; rax <- src + (row_start * width * 4)
mov rdx, r11					; rdx <- result
add rdx, r9						; rdx <- result + (row_start * width * 4)			

; Calculate the number of bytes to copy for the current row (counter) into ecx
mov ecx, r8d					; ecx <- width
shl ecx, 2						; ecx <- width * 4 

copy_byte:						; Copy bytes from src to result for the current row
test ecx, ecx					; if the counter is 0, go to next_row
jz next_row				
mov r9b, byte ptr [rax]			; r9b <- byte from src
mov byte ptr [rdx], r9b			; move byte to result
inc rax							; increment src pointer	
inc rdx							; increment result pointer
dec ecx							; decrement counter
jmp copy_byte					

next_row:						; Increment row_start and loop back to copy_row
inc dword ptr [rsp]
jmp copy_row

copy_succeeded:					; Free stack space and return 1
add rsp, 8
mov eax, 1
ret

invalid_arguments:				; Free stack space and return 0
add rsp, 8
 xor eax, eax
ret

GaussianHorizontalPassASM endp
end