/* SPDX-License-Identifier: GPL-3.0-or-later */
/* ps5_toast_oneshot.c - Dual-ABI One-Shot PS5 Notification ELF Template v1.0.0
 * Compiled with ps5-payload-dev/sdk crt1.o so it works on BOTH legacy :9020
 * (sceKernelDlsym) AND modern :9021 (getpid + kernel R/W) loaders!
 *
 * Host apps clone ps5_toast_oneshot.elf and patch the magic-marked .data block
 * before sending to elfldr (:9021 / :9020).
 */

#include <ps5/kernel.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <unistd.h>

typedef struct {
    int32_t type;                 /* 0x00 */
    int32_t req_id;               /* 0x04 */
    int32_t priority;             /* 0x08 */
    int32_t msg_id;               /* 0x0C */
    int32_t target_id;            /* 0x10 */
    int32_t user_id;              /* 0x14 */
    int32_t unk1;                 /* 0x18 */
    int32_t unk2;                 /* 0x1C */
    int32_t app_id;               /* 0x20 */
    int32_t error_num;            /* 0x24 */
    int32_t unk3;                 /* 0x28 */
    uint8_t use_icon_image_uri;   /* 0x2C */
    char message[1024];           /* 0x2D */
    char uri[1024];               /* 0x42D */
    char unkstr[1024];            /* 0x82D */
} OrbisNotificationRequest;

typedef struct {
    char magic[16];               /* "PS5TOAST_1SHOT!\0" */
    uint32_t version;             /* 1 */
    uint32_t reserved;            /* 0 */
    OrbisNotificationRequest req; /* 0xC30 bytes */
} OneShotPayloadBlock;

_Static_assert(sizeof(OrbisNotificationRequest) == 0xC30, "OrbisNotificationRequest must be 0xC30 bytes");
_Static_assert(sizeof(OneShotPayloadBlock) == 0xC48, "OneShotPayloadBlock must be 0xC48 bytes");

extern int sceKernelSendNotificationRequest(int dev, OrbisNotificationRequest *req, size_t size, int blocking);

/* Must live in .data (non-zero initialized) so host apps can locate and patch it inside the ELF file. */
__attribute__((used, aligned(16)))
OneShotPayloadBlock g_oneshot_payload = {
    .magic = "PS5TOAST_1SHOT!",
    .version = 1,
    .reserved = 0,
    .req = {
        .target_id = -1,
        .use_icon_image_uri = 1,
        .message = "PS5 Debug Toast Ready",
        .uri = "cxml://psnotification/tex_icon_system"
    }
};

static void format_ps5_fw_version(uint32_t fw, char *out, size_t cap) {
    if (fw == 0) {
        snprintf(out, cap, "unknown");
        return;
    }
    unsigned int major = (fw >> 24) & 0xFFu;
    unsigned int minor = (fw >> 16) & 0xFFu;
    snprintf(out, cap, "%x.%02x", major, minor);
}

int main(void) {
    /* Ensure NUL termination even if patched aggressively */
    g_oneshot_payload.req.message[sizeof(g_oneshot_payload.req.message) - 1] = '\0';
    g_oneshot_payload.req.uri[sizeof(g_oneshot_payload.req.uri) - 1] = '\0';
    g_oneshot_payload.req.target_id = -1;

    char fw[16];
    format_ps5_fw_version(kernel_get_fw_version(), fw, sizeof(fw));

    int ret = sceKernelSendNotificationRequest(0, &g_oneshot_payload.req, sizeof(g_oneshot_payload.req), 0);

    char ack[160];
    int len = snprintf(
        ack, sizeof(ack),
        "{\"ok\":%s,\"mode\":\"elfldr_oneshot\",\"icon\":%s,\"fw\":\"%s\",\"ret\":%d}\n",
        (ret == 0) ? "true" : "false",
        g_oneshot_payload.req.use_icon_image_uri ? "true" : "false",
        fw,
        ret);
    if (len > 0) {
        size_t out_len = ((size_t)len >= sizeof(ack)) ? (sizeof(ack) - 1) : (size_t)len;
        (void)write(STDOUT_FILENO, ack, out_len);
    }
    return ret;
}
