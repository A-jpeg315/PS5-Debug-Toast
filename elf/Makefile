# SPDX-License-Identifier: GPL-3.0-or-later
# PS5 Debug Toast — PS5 ELF Payload Build & Verification

PS5_HOST ?=
PS5_PORT ?= 9021
READELF  ?= llvm-readelf
CC       ?= clang

.PHONY: all test verify deploy clean

all:
	chmod +x ./build_elf.sh
	./build_elf.sh

test:
	$(CC) -DHOST_JSON_TEST -O2 -Wall -Wextra -Werror ps5_toastd.c -o ps5_toastd_host_test
	./ps5_toastd_host_test
	rm -f ps5_toastd_host_test

verify:
	$(READELF) -h -l -d ps5_toastd.elf
	$(READELF) -h -l -d ps5_toast_oneshot.elf

deploy:
	@if [ -z "$(PS5_HOST)" ]; then echo "Usage: make deploy PS5_HOST=<PS5_IP> [PS5_PORT=9021]" >&2; exit 2; fi
	@if command -v socat >/dev/null 2>&1; then \
		socat -t 5 - TCP:$(PS5_HOST):$(PS5_PORT) < ps5_toastd.elf; \
	elif command -v nc >/dev/null 2>&1; then \
		nc -w 5 $(PS5_HOST) $(PS5_PORT) < ps5_toastd.elf; \
	else \
		echo "ERROR: Install socat or netcat (nc), or use 'ps5debugtoast --deploy-daemon --ip $(PS5_HOST)'." >&2; exit 1; \
	fi

clean:
	rm -f *.o ps5_toastd_host_test ps5_toastd_host_test.exe
