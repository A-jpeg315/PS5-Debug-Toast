/* SPDX-License-Identifier: GPL-3.0-or-later */
/* ps5_toastd.c - Persistent Low-RAM PS5 Notification Daemon v1.0.1
 * Part of PS5 Debug Toast V1.0.1 (GPL-3.0-or-later component; links ps5-payload-dev/sdk)
 *
 * Protocol: TCP JSON-line server on INADDR_ANY:6969 (override via argv[1])
 * Home-network guard: accepts IPv4 peers only from loopback, RFC 1918, or 169.254.0.0/16.
 *   1. Native-icon Orbis toast (backwards-compatible with v3.0):
 *      {"message":"Title","subMessage":"Subtitle","icon":"cxml://psnotification/tex_default_icon_trophy"}
 *      -> {"ok":true,"mode":"orbis","icon":true,"ret":0}\n
 *
 *   2. Interactive button toast (InteractiveToastTemplateB / ToastTemplateB via libSceNotification.sprx):
 *      {"cmd":"interactive","message":"Title","subMessage":"Body","icon":"download",
 *       "iconType":"Predefined","actionName":"Open Debug Settings",
 *       "actionUrl":"pssettings:play?function=debug_settings","channelType":"Downloads","isLogged":true}
 *      -> {"ok":true,"mode":"interactive","ret":0}\n
 *
 *   3. Daemon health & capability probe:
 *      {"cmd":"ping"}
 *      -> {"ok":true,"daemon":"ps5_toastd","version":"1.0.1","port":6969,
 *          "fw":"13.60","pid":1234,"restMode":"event_flag+sigcont","resumes":0,
 *          "kstuff":true,"kstuffResumeGate":true,"shadowmount":false,
 *          "companions":["kstuff"],"conflicts":[],
 *          "capabilities":["orbis_icon","interactive_toast","native_trophy","native_templates","shutdown"]}\n
 *
 *   4. Graceful shutdown:
 *      {"cmd":"shutdown"}
 *      -> {"ok":true,"status":"stopping"}\n
 */

#ifndef HOST_JSON_TEST

#include <arpa/inet.h>
#include <dlfcn.h>
#include <errno.h>
#include <fcntl.h>
#include <netinet/in.h>
#include <netinet/tcp.h>
#include <poll.h>
#include <ps5/kernel.h>
#include <ps5/klog.h>
#include <ps5/payload.h>
#include <signal.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/socket.h>
#include <sys/stat.h>
#include <sys/syscall.h>
#include <sys/sysctl.h>
#include <sys/time.h>
#include <sys/user.h>
#include <time.h>
#include <unistd.h>
#include "trophy_grade_icons.h"

#else

#include <ctype.h>
#include <errno.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

#endif

#define DAEMON_VERSION "1.0.1"
#define DAEMON_NAME "ps5_toastd"
#define DAEMON_PROC_NAME "ps5_toastd.elf"
#define DEFAULT_PORT 6969
#define MAX_LINE_BYTES 8192
#define IO_TIMEOUT_SEC 5
#define ACCEPT_REBIND_SLEEP_SEC 2
#define ACCEPT_POLL_MS 500
#define REST_MODE_RESUME_SETTLE_MS 1500
#define KSTUFF_RESUME_WAIT_MAX_MS 5000
#define MONOTONIC_SLEEP_JUMP_SEC 10
#define SONY_API_POST_SLEEP_US 200000u
#define SCE_NOTIFICATION_LOCAL_USER_ID_SYSTEM 0xFE

/* PS5 power-state & kstuff-ng-p2k v1.06.3 event flag contracts (read-only Poll!) */
#define SYSTEM_STATE_FLAG_NAME "SceSystemStateMgrInfo"
#define KSTUFF_RESUME_EVENT_NAME "KstuffFpkgResume"
#define EVENT_FLAG_WAITMODE_OR 2u
#define EVENT_FLAG_ALL_BITS UINT64_MAX
#define SYSTEM_STATE_MAIN_ON_STANDBY 500u
#define SYSTEM_STATE_WORKING 1000u
#define KSTUFF_FPKG_RESUME_REQUEST 1ULL
#define KSTUFF_FPKG_SUSPEND_PREPARE 32ULL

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

_Static_assert(sizeof(OrbisNotificationRequest) == 0xC30, "OrbisNotificationRequest must be 0xC30 bytes");

/* Static scratch buffers to keep RAM usage tiny and avoid 3 KiB stack frames */
#ifndef HOST_JSON_TEST
typedef intptr_t kernel_event_flag_t;
extern int sceKernelSetProcessName(const char *name);
extern int sceKernelOpenEventFlag(kernel_event_flag_t *ef, const char *name);
extern int sceKernelPollEventFlag(kernel_event_flag_t ef, uint64_t bit_pattern,
                                  unsigned int wait_mode, uint64_t *result_pattern);
extern int sceKernelCloseEventFlag(kernel_event_flag_t ef);

static volatile sig_atomic_t g_running = 1;
static volatile sig_atomic_t g_resumed = 0;
static uint32_t g_resume_count = 0;
static bool g_has_sys_state_ef = false;
static char g_line_buf[MAX_LINE_BYTES];
static char g_resp_buf[1024];
static OrbisNotificationRequest g_notif_req;
static uint32_t g_fw_raw = 0;
static char g_fw_str[16] = "unknown";
#endif
static char g_tmpl_buf[4096];
static uint32_t g_notif_seq = 0;

static unsigned int ps5_power_state_from_pattern(uint64_t pattern) {
    return (unsigned int)(pattern & 0xFFFFu);
}

static bool ps5_power_state_is_awake(unsigned int state) {
    return state == SYSTEM_STATE_WORKING || state == SYSTEM_STATE_MAIN_ON_STANDBY;
}

typedef struct {
    bool kstuff;
    bool kstuff_resume_gate;
    bool shadowmount;
    bool pldmgr;
    bool elfldr;
    bool etahen;
    bool nexhen;
    bool onionhen;
    bool ps5upload;
    bool ps5debug;
    bool ftpsrv;
    bool klogsrv;
    bool websrv;
    bool shsrv;
    bool nanodns;
    bool backpork;
    bool hush;
    bool custompsnotify;
    bool port_conflict;
} PayloadEnvInfo;

static void format_ps5_fw_version(uint32_t fw, char *out, size_t cap) {
    if (!out || cap == 0) {
        return;
    }
    if (fw == 0) {
        snprintf(out, cap, "unknown");
        return;
    }
    unsigned int major = (fw >> 24) & 0xFFu;
    unsigned int minor = (fw >> 16) & 0xFFu;
    snprintf(out, cap, "%x.%02x", major, minor);
}

static bool is_home_network_ipv4(uint32_t ip_host) {
    uint8_t a = (uint8_t)((ip_host >> 24) & 0xFFu);
    uint8_t b = (uint8_t)((ip_host >> 16) & 0xFFu);
    if (a == 127u) return true;                             /* 127.0.0.0/8 loopback */
    if (a == 10u) return true;                              /* 10.0.0.0/8 RFC 1918 */
    if (a == 172u && b >= 16u && b <= 31u) return true;     /* 172.16.0.0/12 RFC 1918 */
    if (a == 192u && b == 168u) return true;                /* 192.168.0.0/16 RFC 1918 */
    if (a == 169u && b == 254u) return true;                /* 169.254.0.0/16 link-local */
    return false;
}

/* ── Portable Character & UTF-8 Helpers ─────────────────────────────────── */

static char ascii_lower(char c) {
    if (c >= 'A' && c <= 'Z') {
        return (char)(c + ('a' - 'A'));
    }
    return c;
}

static bool starts_with_ci(const char *s, const char *prefix) {
    if (!s || !prefix) {
        return false;
    }
    while (*prefix) {
        if (ascii_lower(*s) != ascii_lower(*prefix)) {
            return false;
        }
        s++;
        prefix++;
    }
    return true;
}

static bool contains_ci(const char *s, const char *needle) {
    if (!s || !needle || !needle[0]) {
        return false;
    }
    size_t nlen = strlen(needle);
    for (; *s; s++) {
        size_t i = 0;
        while (i < nlen && s[i] && ascii_lower(s[i]) == ascii_lower(needle[i])) {
            i++;
        }
        if (i == nlen) {
            return true;
        }
    }
    return false;
}

static void classify_payload_name(const char *name, PayloadEnvInfo *env) {
    if (!name || !name[0] || !env) {
        return;
    }
    if (contains_ci(name, "kstuff")) env->kstuff = true;
    if (contains_ci(name, "shadowmount")) env->shadowmount = true;
    if (contains_ci(name, "pldmgr")) env->pldmgr = true;
    if (contains_ci(name, "elfldr")) env->elfldr = true;
    if (contains_ci(name, "etahen")) env->etahen = true;
    if (contains_ci(name, "nexhen")) env->nexhen = true;
    if (contains_ci(name, "onionhen") || contains_ci(name, "onion_daemon")) env->onionhen = true;
    if (contains_ci(name, "ps5upload")) env->ps5upload = true;
    if (contains_ci(name, "ps5debug")) env->ps5debug = true;
    if (contains_ci(name, "ftpsrv")) env->ftpsrv = true;
    if (contains_ci(name, "klogsrv")) env->klogsrv = true;
    if (contains_ci(name, "websrv")) env->websrv = true;
    if (contains_ci(name, "shsrv")) env->shsrv = true;
    if (contains_ci(name, "nanodns")) env->nanodns = true;
    if (contains_ci(name, "backpork")) env->backpork = true;
    if (contains_ci(name, "hush")) env->hush = true;
    if (contains_ci(name, "custompsnotify") || contains_ci(name, "notifyd")) env->custompsnotify = true;
}

static void append_json_array_item(char *out, size_t cap, size_t *pos, bool *first, const char *item) {
    if (!out || cap == 0 || !pos || !first || !item || *pos + 1 >= cap) {
        return;
    }
    int w = snprintf(out + *pos, cap - *pos, "%s\"%s\"", *first ? "" : ",", item);
    if (w > 0 && (size_t)w < cap - *pos) {
        *pos += (size_t)w;
        *first = false;
    }
}

static void format_companions_json(const PayloadEnvInfo *env, char *out, size_t cap) {
    if (!out || cap < 3) {
        if (out && cap > 0) out[0] = '\0';
        return;
    }
    size_t pos = 0;
    out[pos++] = '[';
    bool first = true;
    if (env) {
        if (env->kstuff) append_json_array_item(out, cap, &pos, &first, "kstuff");
        if (env->shadowmount) append_json_array_item(out, cap, &pos, &first, "shadowmount");
        if (env->pldmgr) append_json_array_item(out, cap, &pos, &first, "pldmgr");
        if (env->elfldr) append_json_array_item(out, cap, &pos, &first, "elfldr");
        if (env->etahen) append_json_array_item(out, cap, &pos, &first, "etahen");
        if (env->nexhen) append_json_array_item(out, cap, &pos, &first, "nexhen");
        if (env->onionhen) append_json_array_item(out, cap, &pos, &first, "onionhen");
        if (env->ps5upload) append_json_array_item(out, cap, &pos, &first, "ps5upload");
        if (env->ps5debug) append_json_array_item(out, cap, &pos, &first, "ps5debug");
        if (env->ftpsrv) append_json_array_item(out, cap, &pos, &first, "ftpsrv");
        if (env->klogsrv) append_json_array_item(out, cap, &pos, &first, "klogsrv");
        if (env->websrv) append_json_array_item(out, cap, &pos, &first, "websrv");
        if (env->shsrv) append_json_array_item(out, cap, &pos, &first, "shsrv");
        if (env->nanodns) append_json_array_item(out, cap, &pos, &first, "nanodns");
        if (env->backpork) append_json_array_item(out, cap, &pos, &first, "backpork");
        if (env->hush) append_json_array_item(out, cap, &pos, &first, "hush");
    }
    if (pos + 1 < cap) {
        out[pos++] = ']';
        out[pos] = '\0';
    } else {
        out[cap - 2] = ']';
        out[cap - 1] = '\0';
    }
}

static void format_conflicts_json(const PayloadEnvInfo *env, uint32_t fw_raw, char *out, size_t cap) {
    if (!out || cap < 3) {
        if (out && cap > 0) out[0] = '\0';
        return;
    }
    size_t pos = 0;
    out[pos++] = '[';
    bool first = true;
    if (env) {
        if (env->port_conflict) append_json_array_item(out, cap, &pos, &first, "port_conflict");
        if (env->custompsnotify) append_json_array_item(out, cap, &pos, &first, "custompsnotify");
        int hen_count = (int)env->etahen + (int)env->nexhen + (int)env->onionhen;
        if (fw_raw >= 0x14000000u && hen_count > 0) {
            append_json_array_item(out, cap, &pos, &first, "hen_on_elnino");
        }
        if (hen_count >= 2) {
            append_json_array_item(out, cap, &pos, &first, "multiple_hens");
        }
    }
    if (pos + 1 < cap) {
        out[pos++] = ']';
        out[pos] = '\0';
    } else {
        out[cap - 2] = ']';
        out[cap - 1] = '\0';
    }
}

static int hex_digit_val(char c) {
    if (c >= '0' && c <= '9') return c - '0';
    if (c >= 'a' && c <= 'f') return 10 + (c - 'a');
    if (c >= 'A' && c <= 'F') return 10 + (c - 'A');
    return -1;
}

static bool parse_hex4(const char *p, uint32_t *out) {
    if (!p[0] || !p[1] || !p[2] || !p[3]) {
        return false;
    }
    int d0 = hex_digit_val(p[0]);
    int d1 = hex_digit_val(p[1]);
    int d2 = hex_digit_val(p[2]);
    int d3 = hex_digit_val(p[3]);
    if (d0 < 0 || d1 < 0 || d2 < 0 || d3 < 0) {
        return false;
    }
    *out = (uint32_t)((d0 << 12) | (d1 << 8) | (d2 << 4) | d3);
    return true;
}

/* Encodes a Unicode scalar value (never surrogates) as UTF-8. Returns bytes written (0 if invalid or no room). */
static size_t encode_utf8(uint32_t cp, char *out, size_t rem) {
    if ((cp >= 0xD800 && cp <= 0xDFFF) || cp > 0x10FFFF) {
        return 0;
    }
    if (cp < 0x80) {
        if (rem < 1) return 0;
        out[0] = (char)cp;
        return 1;
    }
    if (cp < 0x800) {
        if (rem < 2) return 0;
        out[0] = (char)(0xC0 | (cp >> 6));
        out[1] = (char)(0x80 | (cp & 0x3F));
        return 2;
    }
    if (cp < 0x10000) {
        if (rem < 3) return 0;
        out[0] = (char)(0xE0 | (cp >> 12));
        out[1] = (char)(0x80 | ((cp >> 6) & 0x3F));
        out[2] = (char)(0x80 | (cp & 0x3F));
        return 3;
    }
    if (rem < 4) return 0;
    out[0] = (char)(0xF0 | (cp >> 18));
    out[1] = (char)(0x80 | ((cp >> 12) & 0x3F));
    out[2] = (char)(0x80 | ((cp >> 6) & 0x3F));
    out[3] = (char)(0x80 | (cp & 0x3F));
    return 4;
}

/* Trims any trailing incomplete multi-byte UTF-8 sequence before writing NUL. */
static size_t utf8_trim_incomplete(char *buf, size_t len) {
    if (!buf || len == 0) {
        return 0;
    }
    size_t orig = len;
    while (len > 0 && ((unsigned char)buf[len - 1] & 0xC0) == 0x80) {
        len--;
    }
    if (len == 0) {
        buf[0] = '\0';
        return 0;
    }
    unsigned char lead = (unsigned char)buf[len - 1];
    size_t expected = 1;
    if (lead < 0x80) {
        expected = 1;
    } else if ((lead & 0xE0) == 0xC0) {
        expected = 2;
    } else if ((lead & 0xF0) == 0xE0) {
        expected = 3;
    } else if ((lead & 0xF8) == 0xF0) {
        expected = 4;
    } else {
        /* Orphan continuation byte or invalid lead byte */
        buf[len - 1] = '\0';
        return len - 1;
    }
    if ((orig - (len - 1)) < expected) {
        buf[len - 1] = '\0';
        return len - 1;
    }
    buf[orig] = '\0';
    return orig;
}

/* ── Strict Top-Level JSON Parser (Depth-Aware, Surrogate-Pair Safe) ───── */

static const char *skip_ws(const char *p) {
    while (*p == ' ' || *p == '\t' || *p == '\r' || *p == '\n') {
        p++;
    }
    return p;
}

/* Skips a JSON string starting at opening '"', returning pointer right after closing '"'. */
static const char *skip_json_string(const char *p) {
    if (*p != '"') {
        return p;
    }
    p++;
    while (*p) {
        if (*p == '\\' && p[1]) {
            p += 2;
            continue;
        }
        if (*p == '"') {
            return p + 1;
        }
        p++;
    }
    return p;
}

/* Skips any JSON value (string, object, array, number, bool, null). */
static const char *skip_json_value(const char *p) {
    p = skip_ws(p);
    if (*p == '"') {
        return skip_json_string(p);
    }
    if (*p == '{' || *p == '[') {
        int depth = 0;
        while (*p) {
            if (*p == '"') {
                p = skip_json_string(p);
                continue;
            }
            if (*p == '{' || *p == '[') {
                depth++;
            } else if (*p == '}' || *p == ']') {
                depth--;
                p++;
                if (depth <= 0) {
                    return p;
                }
                continue;
            }
            p++;
        }
        return p;
    }
    while (*p && *p != ',' && *p != '}' && *p != ']' &&
           *p != ' ' && *p != '\t' && *p != '\r' && *p != '\n') {
        p++;
    }
    return p;
}

/* Decodes JSON string content starting right after opening '"' into out (UTF-8 safe). */
static const char *decode_json_string(const char *p, char *out, size_t cap) {
    size_t n = 0;
    if (out && cap > 0) {
        out[0] = '\0';
    }
    while (*p && *p != '"') {
        if (*p == '\\' && p[1]) {
            p++;
            char esc = *p;
            if (esc == 'n') {
                if (n + 1 >= cap) break;
                out[n++] = '\n';
            } else if (esc == 'r') {
                if (n + 1 >= cap) break;
                out[n++] = '\r';
            } else if (esc == 't') {
                if (n + 1 >= cap) break;
                out[n++] = '\t';
            } else if (esc == 'b' || esc == 'f') {
                /* Drop control escapes */
            } else if (esc == '"' || esc == '\\' || esc == '/') {
                if (n + 1 >= cap) break;
                out[n++] = esc;
            } else if (esc == 'u') {
                uint32_t cp = 0;
                if (parse_hex4(p + 1, &cp)) {
                    p += 4;
                    if (cp >= 0xD800 && cp <= 0xDBFF) {
                        /* High surrogate: pair with following \uDC00..\uDFFF */
                        uint32_t lo = 0;
                        if (p[1] == '\\' && p[2] == 'u' && parse_hex4(p + 3, &lo) &&
                            lo >= 0xDC00 && lo <= 0xDFFF) {
                            cp = 0x10000u + ((cp - 0xD800u) << 10) + (lo - 0xDC00u);
                            p += 6;
                            size_t w = encode_utf8(cp, out + n, cap - 1 - n);
                            if (w == 0) break;
                            n += w;
                        }
                        /* Lone high surrogate is dropped safely */
                    } else if (cp >= 0xDC00 && cp <= 0xDFFF) {
                        /* Lone low surrogate is dropped safely */
                    } else if (cp >= 0x20 || cp == '\n' || cp == '\t') {
                        size_t w = encode_utf8(cp, out + n, cap - 1 - n);
                        if (w == 0) break;
                        n += w;
                    }
                }
            } else {
                if (n + 1 >= cap) break;
                out[n++] = esc;
            }
        } else if ((unsigned char)*p >= 0x20 || *p == '\t') {
            if (n + 1 >= cap) break;
            out[n++] = *p;
        }
        p++;
    }
    if (out && cap > 0) {
        out[n] = '\0';
        utf8_trim_incomplete(out, n);
    }
    /* Skip any truncated remainder of the string */
    while (*p && *p != '"') {
        if (*p == '\\' && p[1]) p += 2;
        else p++;
    }
    if (*p == '"') p++;
    return p;
}

/* Finds a top-level key in a JSON object and returns pointer to its value, or NULL. */
static const char *json_find_top_level_value(const char *json, const char *key) {
    if (!json || !key) {
        return NULL;
    }
    size_t key_len = strlen(key);
    const char *p = skip_ws(json);
    if (*p != '{') {
        return NULL;
    }
    p = skip_ws(p + 1);
    while (*p && *p != '}') {
        if (*p != '"') {
            return NULL;
        }
        const char *kstart = p + 1;
        const char *kend = skip_json_string(p);
        if (kend <= kstart) {
            return NULL;
        }
        size_t klen = (size_t)(kend - kstart - 1);
        const char *after_key = skip_ws(kend);
        if (*after_key != ':') {
            return NULL;
        }
        const char *val = skip_ws(after_key + 1);
        if (klen == key_len && strncmp(kstart, key, key_len) == 0) {
            return val;
        }
        p = skip_ws(skip_json_value(val));
        if (*p == ',') {
            p = skip_ws(p + 1);
            continue;
        }
        break;
    }
    return NULL;
}

static bool json_get_str(const char *json, const char *key, char *out, size_t cap) {
    if (!out || cap == 0) {
        return false;
    }
    out[0] = '\0';
    const char *val = json_find_top_level_value(json, key);
    if (!val || *val != '"') {
        return false;
    }
    decode_json_string(val + 1, out, cap);
    return true;
}

static bool json_get_bool(const char *json, const char *key, bool fallback) {
    const char *val = json_find_top_level_value(json, key);
    if (!val) {
        return fallback;
    }
    if (strncmp(val, "true", 4) == 0) {
        return true;
    }
    if (strncmp(val, "false", 5) == 0) {
        return false;
    }
    return fallback;
}

/* Extracts a top-level integer value for key; returns fallback if absent or invalid. */
static int json_get_int(const char *json, const char *key, int fallback) {
    const char *val = json_find_top_level_value(json, key);
    if (!val) {
        return fallback;
    }
    char *end = NULL;
    errno = 0;
    long parsed = strtol(val, &end, 10);
    if (errno != 0 || end == val) {
        return fallback;
    }
    if (parsed < -2147483647L) return -2147483647;
    if (parsed > 2147483647L) return 2147483647;
    return (int)parsed;
}

/* Safely JSON-escapes src into dst (NUL-terminated, UTF-8 safe). */
static void json_escape_str(const char *src, char *dst, size_t cap) {
    if (!dst || cap == 0) {
        return;
    }
    if (!src) {
        dst[0] = '\0';
        return;
    }
    size_t n = 0;
    for (const unsigned char *p = (const unsigned char *)src; *p && n + 1 < cap; p++) {
        unsigned char c = *p;
        if (c == '"' || c == '\\') {
            if (n + 2 >= cap) break;
            dst[n++] = '\\';
            dst[n++] = (char)c;
        } else if (c == '\n') {
            if (n + 2 >= cap) break;
            dst[n++] = '\\';
            dst[n++] = 'n';
        } else if (c == '\r') {
            if (n + 2 >= cap) break;
            dst[n++] = '\\';
            dst[n++] = 'r';
        } else if (c == '\t') {
            if (n + 2 >= cap) break;
            dst[n++] = '\\';
            dst[n++] = 't';
        } else if (c < 0x20 || c == 0x7F) {
            continue;
        } else {
            dst[n++] = (char)c;
        }
    }
    dst[n] = '\0';
    utf8_trim_incomplete(dst, n);
}

/* ── Strict URI, Predefined Icon & Channel Validation ───────────────────── */

static bool has_bad_uri_chars(const char *s) {
    for (const unsigned char *p = (const unsigned char *)s; *p; p++) {
        if (*p <= 0x20 || *p == 0x7F || *p == '\\' || *p == '"' || *p == '<' || *p == '>') {
            return true;
        }
    }
    if (strstr(s, "..") != NULL ||
        contains_ci(s, "%2e") ||
        contains_ci(s, "%2f") ||
        contains_ci(s, "%5c")) {
        return true;
    }
    return false;
}

static bool has_valid_http_host(const char *after_scheme) {
    if (!after_scheme || !after_scheme[0]) {
        return false;
    }
    const char *slash = strchr(after_scheme, '/');
    size_t host_len = slash ? (size_t)(slash - after_scheme) : strlen(after_scheme);
    if (host_len == 0) {
        return false;
    }
    /* Reject userinfo (@) in authority */
    if (memchr(after_scheme, '@', host_len) != NULL) {
        return false;
    }
    return true;
}

static bool is_safe_icon_uri(const char *uri) {
    if (!uri || !uri[0] || strlen(uri) > 256 || has_bad_uri_chars(uri)) {
        return false;
    }
    if (starts_with_ci(uri, "cxml://psnotification/")) {
        const char *name = uri + 22;
        if (!name[0]) return false;
        for (const char *p = name; *p; p++) {
            unsigned char c = (unsigned char)*p;
            bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') ||
                      (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-';
            if (!ok) return false;
        }
        return true;
    }
    if (starts_with_ci(uri, "file:///data/")) {
        return uri[13] != '\0';
    }
    if (starts_with_ci(uri, "https://")) {
        return has_valid_http_host(uri + 8);
    }
    if (starts_with_ci(uri, "http://")) {
        return has_valid_http_host(uri + 7);
    }
    return false;
}

static bool is_safe_action_url(const char *url) {
    if (!url || !url[0] || strlen(url) > 256 || has_bad_uri_chars(url)) {
        return false;
    }
    if (starts_with_ci(url, "pssettings:")) return url[11] != '\0';
    if (starts_with_ci(url, "psgamehub:")) return url[10] != '\0';
    if (starts_with_ci(url, "psgm:")) return url[5] != '\0';
    if (starts_with_ci(url, "psapp:")) return url[6] != '\0';
    if (starts_with_ci(url, "https://")) return has_valid_http_host(url + 8);
    if (starts_with_ci(url, "http://")) return has_valid_http_host(url + 7);
    return false;
}

static bool is_safe_predefined_icon(const char *name) {
    if (!name || !name[0]) return false;
    size_t len = strlen(name);
    if (len > 32) return false;
    for (size_t i = 0; i < len; i++) {
        unsigned char c = (unsigned char)name[i];
        bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') ||
                  (c >= '0' && c <= '9') || c == '_' || c == '-';
        if (!ok) return false;
    }
    return true;
}

static const char *normalize_channel_type(const char *ch) {
    static const char *const allowed[] = {
        "Downloads", "Uploads", "SystemFeedback", "SystemError",
        "ServiceFeedback", "ServiceError", "Trophies", "FriendRequest",
        "WhenFriendsGoOnline", "Messages", "Party", "GameInvites",
        "Capture", "System", "Trophy", "Friends", "Game"
    };
    if (!ch || !ch[0]) {
        return "Downloads";
    }
    for (size_t i = 0; i < sizeof(allowed) / sizeof(allowed[0]); i++) {
        if (strcmp(ch, allowed[i]) == 0) {
            return allowed[i];
        }
    }
    return "Downloads";
}

static const char *normalize_sound_effect(const char *raw) {
    if (!raw || !raw[0] || starts_with_ci(raw, "default")) {
        return NULL;
    }
    if (starts_with_ci(raw, "none")) {
        return "none";
    }
    if (starts_with_ci(raw, "platinum") || strcmp(raw, "psfx_platinum_trophy_toast") == 0) {
        return "psfx_platinum_trophy_toast";
    }
    if (starts_with_ci(raw, "trophy") || strcmp(raw, "psfx_trophy_toast") == 0) {
        return "psfx_trophy_toast";
    }
    return NULL;
}

/* ── UTC Timestamps & InteractiveToastTemplateB / ToastTemplateB Builder ── */

static void format_iso8601_utc(time_t sec, long nsec, char *out, size_t cap) {
    struct tm tm_utc;
    memset(&tm_utc, 0, sizeof(tm_utc));
#if defined(_WIN32)
    gmtime_s(&tm_utc, &sec);
#else
    gmtime_r(&sec, &tm_utc);
#endif
    long ms = nsec / 1000000L;
    if (ms < 0) ms = 0;
    if (ms > 999) ms = 999;
    snprintf(out, cap, "%04d-%02d-%02dT%02d:%02d:%02d.%03ldZ",
             tm_utc.tm_year + 1900,
             tm_utc.tm_mon + 1,
             tm_utc.tm_mday,
             tm_utc.tm_hour,
             tm_utc.tm_min,
             tm_utc.tm_sec,
             ms);
}

static uint32_t next_numeric_notification_id(void) {
    g_notif_seq++;
#ifndef HOST_JSON_TEST
    uint32_t rnd = arc4random();
#else
    uint32_t rnd = (uint32_t)time(NULL) ^ (g_notif_seq * 2654435761u);
#endif
    return 100000000u + ((rnd ^ g_notif_seq) % 900000000u);
}

/* Builds InteractiveToastTemplateB (with action button) or ToastTemplateB (no action) JSON.
 * Returns written length >= 0 on success, -1 on overflow, -2 on invalid icon URI. */
static int build_interactive_template(
    char *out_buf,
    size_t out_cap,
    const char *title,
    const char *subtitle,
    const char *icon,
    const char *icon_type,
    const char *action_name,
    const char *action_url,
    const char *channel_type,
    uint32_t notif_id,
    time_t now_sec,
    long now_nsec) {

    bool use_url_icon = (icon_type && strcmp(icon_type, "Url") == 0);
    if (use_url_icon) {
        if (!is_safe_icon_uri(icon)) {
            return -2;
        }
    }
    const char *safe_icon = use_url_icon
        ? icon
        : ((icon && is_safe_predefined_icon(icon)) ? icon : "download");

    const char *safe_channel = normalize_channel_type(channel_type);
    bool has_action = (action_url && is_safe_action_url(action_url));

    char e_title[512];
    char e_sub[1024];
    char e_icon[512];
    char e_action_name[256];
    char e_action_url[512];
    char created_iso[32];

    json_escape_str(title, e_title, sizeof(e_title));
    json_escape_str(subtitle ? subtitle : "", e_sub, sizeof(e_sub));
    json_escape_str(safe_icon, e_icon, sizeof(e_icon));
    json_escape_str((action_name && action_name[0]) ? action_name : "Open", e_action_name, sizeof(e_action_name));
    json_escape_str((action_url && action_url[0]) ? action_url : "", e_action_url, sizeof(e_action_url));

    format_iso8601_utc(now_sec, now_nsec, created_iso, sizeof(created_iso));

    int written;
    if (has_action) {
        written = snprintf(
            out_buf, out_cap,
            "{"
              "\"rawData\":{"
                "\"viewTemplateType\":\"InteractiveToastTemplateB\","
                "\"channelType\":\"%s\","
                "\"useCaseId\":\"IDC\","
                "\"toastOverwriteType\":\"No\","
                "\"isImmediate\":true,"
                "\"priority\":100,"
                "\"viewData\":{"
                  "\"icon\":{\"type\":\"%s\",\"parameters\":{\"%s\":\"%s\"}},"
                  "\"message\":{\"body\":\"%s\"},"
                  "\"subMessage\":{\"body\":\"%s\"},"
                  "\"actions\":[{"
                    "\"actionName\":\"%s\","
                    "\"actionType\":\"DeepLink\","
                    "\"defaultFocus\":true,"
                    "\"parameters\":{\"actionUrl\":\"%s\"}"
                  "}]"
                "},"
                "\"platformViews\":{"
                  "\"previewDisabled\":{"
                    "\"viewData\":{"
                      "\"icon\":{\"type\":\"Predefined\",\"parameters\":{\"icon\":\"download\"}},"
                      "\"message\":{\"body\":\"%s\"}"
                    "}"
                  "}"
                "}"
              "},"
              "\"createdDateTime\":\"%s\","
              "\"localNotificationId\":\"%u\""
            "}",
            safe_channel,
            use_url_icon ? "Url" : "Predefined",
            use_url_icon ? "url" : "icon",
            e_icon,
            e_title,
            e_sub,
            e_action_name,
            e_action_url,
            e_title,
            created_iso,
            notif_id);
    } else {
        written = snprintf(
            out_buf, out_cap,
            "{"
              "\"rawData\":{"
                "\"viewTemplateType\":\"ToastTemplateB\","
                "\"channelType\":\"%s\","
                "\"useCaseId\":\"IDC\","
                "\"toastOverwriteType\":\"No\","
                "\"isImmediate\":true,"
                "\"priority\":100,"
                "\"viewData\":{"
                  "\"icon\":{\"type\":\"%s\",\"parameters\":{\"%s\":\"%s\"}},"
                  "\"message\":{\"body\":\"%s\"},"
                  "\"subMessage\":{\"body\":\"%s\"}"
                "},"
                "\"platformViews\":{"
                  "\"previewDisabled\":{"
                    "\"viewData\":{"
                      "\"icon\":{\"type\":\"Predefined\",\"parameters\":{\"icon\":\"download\"}},"
                      "\"message\":{\"body\":\"%s\"}"
                    "}"
                  "}"
                "}"
              "},"
              "\"createdDateTime\":\"%s\","
              "\"localNotificationId\":\"%u\""
            "}",
            safe_channel,
            use_url_icon ? "Url" : "Predefined",
            use_url_icon ? "url" : "icon",
            e_icon,
            e_title,
            e_sub,
            e_title,
            created_iso,
            notif_id);
    }

    if (written < 0 || (size_t)written >= out_cap) {
        return -1;
    }
    return written;
}

static const char *normalize_trophy_grade(
    const char *raw,
    const char **grade_icon,
    const char **sound_fx,
    int *ub,
    int *us,
    int *ug,
    int *up) {

    *ub = 0; *us = 0; *ug = 0; *up = 0;
    if (raw && (starts_with_ci(raw, "platinum") || strcmp(raw, "1") == 0)) {
        *grade_icon = "trophy_grade1_platinum";
        *sound_fx = "psfx_platinum_trophy_toast";
        *up = 1;
        return "platinum";
    }
    if (raw && (starts_with_ci(raw, "gold") || strcmp(raw, "2") == 0)) {
        *grade_icon = "trophy_grade2_gold";
        *sound_fx = "psfx_trophy_toast";
        *ug = 1;
        return "gold";
    }
    if (raw && (starts_with_ci(raw, "silver") || strcmp(raw, "3") == 0)) {
        *grade_icon = "trophy_grade3_silver";
        *sound_fx = "psfx_trophy_toast";
        *us = 1;
        return "silver";
    }
    *grade_icon = "trophy_grade4_bronze";
    *sound_fx = "psfx_trophy_toast";
    *ub = 1;
    return "bronze";
}

/* Builds Sony's native InteractiveToastTrophy JSON payload (Trophies channel, grade badge, PS5 chime).
 * Returns written length >= 0 on success, -1 on overflow, -2 on invalid icon_url. */
static int build_trophy_template(
    char *out_buf,
    size_t out_cap,
    const char *trophy_name,
    const char *game_name,
    const char *grade_raw,
    int progress,
    const char *icon_url,
    const char *grade_icon_dir,
    uint32_t notif_id,
    time_t now_sec,
    long now_nsec,
    const char **out_grade) {

    bool has_url_icon = (icon_url && icon_url[0] != '\0');
    if (has_url_icon && !is_safe_icon_uri(icon_url)) {
        return -2;
    }
    if (progress < 0) progress = 0;
    if (progress > 100) progress = 100;

    const char *grade_icon = NULL;
    const char *sound_fx = NULL;
    int ub = 0, us = 0, ug = 0, up = 0;
    const char *grade = normalize_trophy_grade(grade_raw, &grade_icon, &sound_fx, &ub, &us, &ug, &up);
    if (out_grade) {
        *out_grade = grade;
    }

    char resolved_icon[320];
    resolved_icon[0] = '\0';
    bool use_url = false;
    if (has_url_icon) {
        snprintf(resolved_icon, sizeof(resolved_icon), "%s", icon_url);
        use_url = true;
    } else if (grade_icon_dir && grade_icon_dir[0]) {
        snprintf(resolved_icon, sizeof(resolved_icon), "%s/trophy_v2_%s.png", grade_icon_dir, grade);
        use_url = true;
    }

    char e_name[512];
    char e_game[512];
    char e_icon[512];
    char created_iso[32];

    json_escape_str(trophy_name, e_name, sizeof(e_name));
    json_escape_str((game_name && game_name[0]) ? game_name : "PS5 Debug Toast", e_game, sizeof(e_game));
    json_escape_str(resolved_icon, e_icon, sizeof(e_icon));

    format_iso8601_utc(now_sec, now_nsec, created_iso, sizeof(created_iso));

    char view_icon_json[640];
    if (use_url) {
        snprintf(view_icon_json, sizeof(view_icon_json),
                 "\"type\":\"Url\",\"parameters\":{\"url\":\"%s\"}", e_icon);
    } else {
        snprintf(view_icon_json, sizeof(view_icon_json),
                 "\"type\":\"Predefined\",\"parameters\":{\"icon\":\"trophies\"}");
    }

    int written = snprintf(
        out_buf, out_cap,
        "{"
          "\"rawData\":{"
            "\"bundleName\":\"local:Trophy\","
            "\"channelType\":\"Trophies\","
            "\"isImmediate\":true,"
            "\"priority\":1,"
            "\"soundEffect\":\"%s\","
            "\"toastOverwriteType\":\"No\","
            "\"useCaseId\":\"NUC55\","
            "\"viewTemplateType\":\"InteractiveToastTrophy\","
            "\"platformViews\":{"
              "\"previewDisabled\":{"
                "\"viewData\":{"
                  "\"icon\":{\"type\":\"Predefined\",\"parameters\":{\"icon\":\"trophies\"}},"
                  "\"message\":{\"body\":\"Trophy earned!\"}"
                "}"
              "}"
            "},"
            "\"viewData\":{"
              "\"icon\":{%s},"
              "\"message\":{\"body\":\"%s\"},"
              "\"subMessage\":{\"body\":\"Trophy earned!\"},"
              "\"parameters\":{"
                "\"game\":{"
                  "\"progressText\":\"%d%%\","
                  "\"trophySetIcon\":\"%s\","
                  "\"trophySetName\":\"%s\","
                  "\"unlockedBronze\":%d,"
                  "\"unlockedGold\":%d,"
                  "\"unlockedPlatinum\":%d,"
                  "\"unlockedSilver\":%d"
                "},"
                "\"label\":{\"earned\":\"Earned\",\"progress\":\"Total trophy progress\"},"
                "\"secondaryText\":\"%s\","
                "\"trophy\":{\"gradeIcon\":\"%s\",\"name\":\"%s\",\"uri\":\"%s\"},"
                "\"useCaseId\":\"NUC55\""
              "}"
            "}"
          "},"
          "\"createdDateTime\":\"%s\","
          "\"localNotificationId\":\"%u\""
        "}",
        sound_fx,
        view_icon_json,
        e_name,
        progress,
        e_icon,
        e_game,
        ub, ug, up, us,
        e_game,
        grade_icon,
        e_name,
        e_icon,
        created_iso,
        notif_id);

    if (written < 0 || (size_t)written >= out_cap) {
        return -1;
    }
    return written;
}

/* Builds overlay-safe ToastTemplateA/B payloads styled for PS5 system scenarios
 * (Messages, Friend Request, Friend Online, Party, Volume, Mix, Device, IconOnly, Custom A/B).
 * Avoids non-DB indicator templates and PSN-hydration social templates that can wedge
 * SceShellUI's rnps-notification-overlay (NPXS40011) when sent via sceNotificationSend(isLogged=true).
 * Returns written length >= 0 on success, -1 on overflow, -2 on unknown template. */
static int build_native_template(
    char *out_buf,
    size_t out_cap,
    const char *tmpl,
    const char *title,
    const char *subtitle,
    const char *extra,
    const char *icon_raw,
    const char *channel_raw,
    const char *sound_raw,
    int value_pct,
    const char *device_raw,
    const char *battery_raw,
    uint32_t notif_id,
    time_t now_sec,
    long now_nsec) {

    if (!tmpl || !tmpl[0]) return -2;
    if (value_pct < 0) value_pct = 0;
    if (value_pct > 100) value_pct = 100;

    char e_title[512], e_sub[512], e_extra[512], e_icon[128];
    char created_iso[32], sound_field[96];

    json_escape_str(title ? title : "", e_title, sizeof(e_title));
    json_escape_str(subtitle ? subtitle : "", e_sub, sizeof(e_sub));
    json_escape_str(extra ? extra : "", e_extra, sizeof(e_extra));

    const char *safe_icon = (icon_raw && is_safe_predefined_icon(icon_raw)) ? icon_raw : NULL;
    const char *sound_fx = normalize_sound_effect(sound_raw);
    if (sound_fx) {
        snprintf(sound_field, sizeof(sound_field), "\"soundEffect\":\"%s\",", sound_fx);
    } else {
        sound_field[0] = '\0';
    }

    format_iso8601_utc(now_sec, now_nsec, created_iso, sizeof(created_iso));

    const char *view_tmpl = "ToastTemplateA";
    const char *channel = "SystemFeedback";
    const char *default_icon = "system";
    const char *msg_body = e_title;
    const char *sub_body = e_sub;
    const char *extra_body = "";
    char synth_sub[128];
    synth_sub[0] = '\0';

    if (strcmp(tmpl, "message") == 0) {
        view_tmpl = "ToastTemplateB";
        channel = "Messages";
        default_icon = "messages";
        msg_body = e_title[0] ? e_title : "Sent you a message.";
        sub_body = e_sub[0] ? e_sub : "PSN Player";
    } else if (strcmp(tmpl, "friend_request") == 0) {
        view_tmpl = "ToastTemplateB";
        channel = "FriendRequest";
        default_icon = "people";
        msg_body = e_title[0] ? e_title : "PSN Player";
        sub_body = e_sub[0] ? e_sub : "Wants to become friends";
    } else if (strcmp(tmpl, "friend_online") == 0) {
        view_tmpl = "ToastTemplateB";
        channel = "WhenFriendsGoOnline";
        default_icon = "ps_user";
        msg_body = e_title[0] ? e_title : "Your friend just came online.";
        sub_body = e_sub[0] ? e_sub : "PSN Friend";
    } else if (strcmp(tmpl, "party") == 0) {
        view_tmpl = "ToastTemplateB";
        channel = "Party";
        default_icon = "headset";
        msg_body = e_title[0] ? e_title : "Invited you to a party.";
        sub_body = e_sub[0] ? e_sub : "Party Host";
    } else if (strcmp(tmpl, "volume") == 0) {
        view_tmpl = "ToastTemplateA";
        channel = "SystemFeedback";
        default_icon = "sound_speaking";
        msg_body = e_title[0] ? e_title : "Audio Volume";
        if (e_sub[0]) {
            sub_body = e_sub;
        } else {
            snprintf(synth_sub, sizeof(synth_sub), "Level: %d%%", value_pct);
            sub_body = synth_sub;
        }
    } else if (strcmp(tmpl, "mix") == 0) {
        view_tmpl = "ToastTemplateA";
        channel = "SystemFeedback";
        default_icon = "sound_level_game_up_party_down";
        msg_body = e_title[0] ? e_title : "Audio Balance";
        if (e_sub[0]) {
            sub_body = e_sub;
        } else {
            snprintf(synth_sub, sizeof(synth_sub), "Game %d%% \\u00B7 Chat %d%%", value_pct, 100 - value_pct);
            sub_body = synth_sub;
        }
    } else if (strcmp(tmpl, "device") == 0) {
        bool is_psmove = (device_raw && strcmp(device_raw, "psmove") == 0);
        bool is_empty = (battery_raw && (strcmp(battery_raw, "empty") == 0 || strcmp(battery_raw, "battery_empty") == 0));
        bool is_low = (battery_raw && (strcmp(battery_raw, "low") == 0 || strcmp(battery_raw, "battery_low") == 0));
        view_tmpl = "ToastTemplateA";
        channel = "SystemFeedback";
        default_icon = (is_empty || is_low) ? "error_message_caution" : "system";
        msg_body = e_title[0] ? e_title : (is_psmove ? "PlayStation Move" : "DualSense Wireless Controller");
        if (e_sub[0]) {
            sub_body = e_sub;
        } else {
            sub_body = is_empty ? "Battery empty" : (is_low ? "Battery low" : "Connected");
        }
    } else if (strcmp(tmpl, "icon_only") == 0) {
        view_tmpl = "ToastTemplateA";
        channel = "SystemFeedback";
        default_icon = "mic_mute_status";
        msg_body = e_title[0] ? e_title : "System Indicator";
        sub_body = e_sub;
    } else if (strcmp(tmpl, "custom_a") == 0 || strcmp(tmpl, "custom_b") == 0) {
        view_tmpl = (strcmp(tmpl, "custom_b") == 0) ? "ToastTemplateB" : "ToastTemplateA";
        channel = (channel_raw && channel_raw[0]) ? normalize_channel_type(channel_raw) : "SystemFeedback";
        default_icon = "system";
        msg_body = e_title[0] ? e_title : "PS5 Debug Toast";
        sub_body = e_sub;
        extra_body = e_extra;
    } else {
        return -2;
    }

    json_escape_str(safe_icon ? safe_icon : default_icon, e_icon, sizeof(e_icon));

    char sub_part[600];
    char extra_part[600];
    if (sub_body && sub_body[0]) snprintf(sub_part, sizeof(sub_part), ",\"subMessage\":{\"body\":\"%s\"}", sub_body);
    else sub_part[0] = '\0';
    if (extra_body && extra_body[0]) snprintf(extra_part, sizeof(extra_part), ",\"extraMessage\":{\"body\":\"%s\"}", extra_body);
    else extra_part[0] = '\0';

    int written = snprintf(
        out_buf, out_cap,
        "{\"rawData\":{"
          "\"viewTemplateType\":\"%s\","
          "\"useCaseId\":\"IDC\","
          "\"channelType\":\"%s\","
          "\"toastOverwriteType\":\"No\","
          "\"isImmediate\":true,\"priority\":100,%s"
          "\"viewData\":{"
            "\"icon\":{\"type\":\"Predefined\",\"parameters\":{\"icon\":\"%s\"}},"
            "\"message\":{\"body\":\"%s\"}%s%s"
          "}"
        "},\"createdDateTime\":\"%s\",\"localNotificationId\":\"%u\"}",
        view_tmpl,
        channel,
        sound_field,
        e_icon,
        msg_body,
        sub_part,
        extra_part,
        created_iso,
        notif_id);

    if (written < 0 || (size_t)written >= out_cap) {
        return -1;
    }
    return written;
}

#ifndef HOST_JSON_TEST

static char g_trophy_icon_dir[64] = "";

static bool write_asset_file(const char *path, const unsigned char *data, size_t len) {
    struct stat st;
    if (stat(path, &st) == 0 && (size_t)st.st_size == len) {
        chmod(path, 0666);
        return true;
    }

    char tmp[128];
    int tlen = snprintf(tmp, sizeof(tmp), "%s.tmp", path);
    bool use_tmp = (tlen > 0 && (size_t)tlen < sizeof(tmp));
    const char *target = use_tmp ? tmp : path;

    int fd = open(target, O_WRONLY | O_CREAT | O_TRUNC, 0666);
    if (fd < 0 && use_tmp) {
        use_tmp = false;
        target = path;
        fd = open(target, O_WRONLY | O_CREAT | O_TRUNC, 0666);
    }
    if (fd < 0) {
        return false;
    }
    size_t written = 0;
    while (written < len) {
        ssize_t n = write(fd, data + written, len - written);
        if (n <= 0) {
            close(fd);
            if (use_tmp) unlink(tmp);
            return false;
        }
        written += (size_t)n;
    }
    close(fd);
    chmod(target, 0666);

    if (use_tmp) {
        if (rename(tmp, path) != 0) {
            unlink(tmp);
            /* Fallback to direct write if rename across mount/dir fails */
            fd = open(path, O_WRONLY | O_CREAT | O_TRUNC, 0666);
            if (fd < 0) {
                return false;
            }
            written = 0;
            while (written < len) {
                ssize_t n = write(fd, data + written, len - written);
                if (n <= 0) {
                    close(fd);
                    return false;
                }
                written += (size_t)n;
            }
            close(fd);
            chmod(path, 0666);
        }
    }
    return true;
}

static bool stage_trophy_icons_in_dir(const char *dir) {
    mkdir(dir, 0777);
    chmod(dir, 0777);
    char p_bronze[96], p_silver[96], p_gold[96], p_plat[96];
    snprintf(p_bronze, sizeof(p_bronze), "%s/trophy_v2_bronze.png", dir);
    snprintf(p_silver, sizeof(p_silver), "%s/trophy_v2_silver.png", dir);
    snprintf(p_gold, sizeof(p_gold), "%s/trophy_v2_gold.png", dir);
    snprintf(p_plat, sizeof(p_plat), "%s/trophy_v2_platinum.png", dir);

    bool ok = true;
    ok = write_asset_file(p_bronze, kTrophyBronzePng, kTrophyBronzePng_len) && ok;
    ok = write_asset_file(p_silver, kTrophySilverPng, kTrophySilverPng_len) && ok;
    ok = write_asset_file(p_gold, kTrophyGoldPng, kTrophyGoldPng_len) && ok;
    ok = write_asset_file(p_plat, kTrophyPlatinumPng, kTrophyPlatinumPng_len) && ok;

    struct stat st;
    return ok && stat(p_plat, &st) == 0 && st.st_size > 0;
}

static void ensure_trophy_grade_icons(void) {
    if (g_trophy_icon_dir[0] != '\0') {
        char check[96];
        snprintf(check, sizeof(check), "%s/trophy_v2_platinum.png", g_trophy_icon_dir);
        struct stat st;
        if (stat(check, &st) == 0 && st.st_size > 0) {
            return;
        }
    }

    mkdir("/user/data", 0777);
    if (stage_trophy_icons_in_dir("/user/data/ps5toast")) {
        snprintf(g_trophy_icon_dir, sizeof(g_trophy_icon_dir), "/user/data/ps5toast");
        return;
    }

    if (stage_trophy_icons_in_dir("/data/ps5toast")) {
        struct stat st;
        if (stat("/user/data/ps5toast/trophy_v2_platinum.png", &st) == 0 && st.st_size > 0) {
            snprintf(g_trophy_icon_dir, sizeof(g_trophy_icon_dir), "/user/data/ps5toast");
        } else {
            snprintf(g_trophy_icon_dir, sizeof(g_trophy_icon_dir), "/data/ps5toast");
        }
        return;
    }

    g_trophy_icon_dir[0] = '\0';
    klog_printf("ps5_toastd: failed to stage trophy grade PNGs\n");
}

/* ── PS5 Runtime Notification, Lifecycle & Socket Helpers ───────────────── */

typedef int (*sce_notif_send_fn)(int user_id, bool is_logged, const char *payload);
extern int sceKernelSendNotificationRequest(int dev, OrbisNotificationRequest *req, size_t size, int blocking);

static sce_notif_send_fn g_sce_notif_send = NULL;
static void *g_sce_notif_handle = NULL;
static bool g_sce_notif_has_failed = false;
static time_t g_sce_notif_last_fail_sec = 0;

static void handle_stop_signal(int sig) {
    (void)sig;
    g_running = 0;
}

/* Uses libc.a -> crt1.o POSIX dlopen/dlsym (works on BOTH legacy :9020 and modern getpid :9021 loaders!).
 * Never calls dlclose() and never hard-links -lSceNotification (avoids ps5-payload-dev/sdk#37 crash).
 * Caches permanently on success; on failure, rate-limits retries to once every 10s. */
static sce_notif_send_fn resolve_sce_notification_send(void) {
    if (g_sce_notif_send) {
        return g_sce_notif_send;
    }
    struct timespec now;
    clock_gettime(CLOCK_MONOTONIC, &now);
    if (g_sce_notif_has_failed && (now.tv_sec - g_sce_notif_last_fail_sec) < 10) {
        return NULL;
    }

    /* 1. Check if already loaded in process address space */
    void *sym = dlsym(RTLD_DEFAULT, "sceNotificationSend");
    if (sym) {
        g_sce_notif_send = (sce_notif_send_fn)sym;
        g_sce_notif_has_failed = false;
        return g_sce_notif_send;
    }

    static const struct {
        const char *path;
        int flags;
    } candidates[] = {
        { "libSceNotification.sprx", RTLD_LAZY },
        { "libSceNotification.sprx", RTLD_NOW },
        { "/system/common/lib/libSceNotification.sprx", RTLD_LAZY },
        { "/system/priv/lib/libSceNotification.sprx", RTLD_LAZY },
        { "/system_ex/common_ex/lib/libSceNotification.sprx", RTLD_LAZY }
    };

    for (size_t i = 0; i < sizeof(candidates) / sizeof(candidates[0]); i++) {
        void *h = dlopen(candidates[i].path, candidates[i].flags);
        if (!h) {
            continue;
        }
        sym = dlsym(h, "sceNotificationSend");
        if (sym) {
            g_sce_notif_handle = h;
            g_sce_notif_send = (sce_notif_send_fn)sym;
            g_sce_notif_has_failed = false;
            klog_printf("ps5_toastd: resolved sceNotificationSend via %s (fw=%s)\n",
                        candidates[i].path, g_fw_str);
            return g_sce_notif_send;
        }
        klog_printf("ps5_toastd: dlsym(sceNotificationSend) failed in %s (fw=%s): %s\n",
                    candidates[i].path, g_fw_str, dlerror());
    }

    g_sce_notif_has_failed = true;
    g_sce_notif_last_fail_sec = now.tv_sec;
    klog_printf("ps5_toastd: libSceNotification.sprx unavailable (fw=%s): %s\n",
                g_fw_str, dlerror());
    return NULL;
}

enum {
    LOOPBACK_PORT_FREE = 0,
    LOOPBACK_PORT_PRIOR_SELF = 1,
    LOOPBACK_PORT_FOREIGN_CONFLICT = 2
};

static void handle_sigcont(int sig) {
    (void)sig;
    g_resumed = 1;
}

static void interruptible_sleep_ms(int total_ms) {
    int remaining = total_ms;
    while (remaining > 0 && g_running) {
        int step = (remaining > 150) ? 150 : remaining;
        usleep((useconds_t)(step * 1000));
        remaining -= step;
    }
}

static bool poll_ps5_system_state(kernel_event_flag_t *ef, unsigned int *out_state) {
    if (!ef || !out_state) {
        return false;
    }
    if (*ef < 0) {
        kernel_event_flag_t opened = -1;
        if (sceKernelOpenEventFlag(&opened, SYSTEM_STATE_FLAG_NAME) < 0) {
            g_has_sys_state_ef = false;
            return false;
        }
        *ef = opened;
        g_has_sys_state_ef = true;
    }

    uint64_t pattern = 0;
    if (sceKernelPollEventFlag(*ef, EVENT_FLAG_ALL_BITS, EVENT_FLAG_WAITMODE_OR, &pattern) < 0) {
        sceKernelCloseEventFlag(*ef);
        *ef = -1;
        g_has_sys_state_ef = false;
        return false;
    }

    *out_state = ps5_power_state_from_pattern(pattern);
    return true;
}

/* Waits for network stack settle + kstuff-ng-p2k v1.06.3 resume gate (read-only Poll, never Set/Clear). */
static void wait_for_resume_settle(void) {
    interruptible_sleep_ms(REST_MODE_RESUME_SETTLE_MS);
    if (!g_running) {
        return;
    }

    kernel_event_flag_t kstuff_ef = -1;
    if (sceKernelOpenEventFlag(&kstuff_ef, KSTUFF_RESUME_EVENT_NAME) < 0) {
        return;
    }

    int waited = 0;
    while (waited < KSTUFF_RESUME_WAIT_MAX_MS && g_running) {
        uint64_t bits = 0;
        if (sceKernelPollEventFlag(kstuff_ef, EVENT_FLAG_ALL_BITS, EVENT_FLAG_WAITMODE_OR, &bits) < 0) {
            break;
        }
        if ((bits & (KSTUFF_FPKG_RESUME_REQUEST | KSTUFF_FPKG_SUSPEND_PREPARE)) == 0) {
            break;
        }
        interruptible_sleep_ms(150);
        waited += 150;
    }
    sceKernelCloseEventFlag(kstuff_ef);
}

static int connect_loopback_nonblock(int port) {
    int fd = socket(AF_INET, SOCK_STREAM, 0);
    if (fd < 0) {
        return -1;
    }
    int flags = fcntl(fd, F_GETFL, 0);
    if (flags >= 0) {
        (void)fcntl(fd, F_SETFL, flags | O_NONBLOCK);
    }

    struct sockaddr_in addr;
    memset(&addr, 0, sizeof(addr));
    addr.sin_family = AF_INET;
    addr.sin_port = htons((uint16_t)port);
    addr.sin_addr.s_addr = htonl(INADDR_LOOPBACK);

    int rc = connect(fd, (struct sockaddr *)&addr, sizeof(addr));
    if (rc < 0 && errno != EINPROGRESS) {
        close(fd);
        return -1;
    }

    struct pollfd pfd;
    pfd.fd = fd;
    pfd.events = POLLOUT;
    pfd.revents = 0;
    if (poll(&pfd, 1, 300) <= 0 || !(pfd.revents & POLLOUT)) {
        close(fd);
        return -1;
    }

    int so_err = 0;
    socklen_t so_len = sizeof(so_err);
    if (getsockopt(fd, SOL_SOCKET, SO_ERROR, &so_err, &so_len) < 0 || so_err != 0) {
        close(fd);
        return -1;
    }
    return fd;
}

static int probe_loopback_port(int port) {
    int fd = connect_loopback_nonblock(port);
    if (fd < 0) {
        return LOOPBACK_PORT_FREE;
    }

    static const char kPingMsg[] = "{\"cmd\":\"ping\"}\n";
#ifdef MSG_NOSIGNAL
    int sflags = MSG_NOSIGNAL;
#else
    int sflags = 0;
#endif
    bool is_prior_self = false;
    if (send(fd, kPingMsg, sizeof(kPingMsg) - 1, sflags) > 0) {
        struct pollfd pfd;
        pfd.fd = fd;
        pfd.events = POLLIN;
        pfd.revents = 0;
        if (poll(&pfd, 1, 250) > 0 && (pfd.revents & POLLIN)) {
            char reply[256];
            ssize_t n = read(fd, reply, sizeof(reply) - 1);
            if (n > 0) {
                reply[n] = '\0';
                if (strstr(reply, "\"" DAEMON_NAME "\"") != NULL) {
                    is_prior_self = true;
                }
            }
        }
    }
    close(fd);

    if (!is_prior_self) {
        return LOOPBACK_PORT_FOREIGN_CONFLICT;
    }

    /* Confirmed prior ps5_toastd instance: request clean shutdown on a fresh connection. */
    int sfd = connect_loopback_nonblock(port);
    if (sfd >= 0) {
        static const char kShutdownMsg[] = "{\"cmd\":\"shutdown\"}\n";
        if (send(sfd, kShutdownMsg, sizeof(kShutdownMsg) - 1, sflags) > 0) {
            klog_printf("ps5_toastd: sent loopback shutdown to prior instance on :%d\n", port);
            struct pollfd pfd;
            pfd.fd = sfd;
            pfd.events = POLLIN;
            pfd.revents = 0;
            if (poll(&pfd, 1, 150) > 0 && (pfd.revents & POLLIN)) {
                char discard[128];
                (void)read(sfd, discard, sizeof(discard));
            }
        }
        close(sfd);
        usleep(150000);
    }
    return LOOPBACK_PORT_PRIOR_SELF;
}

/* Single KERN_PROC_PROC pass: surveys companion/conflicting payloads and optionally stops prior ps5_toastd. */
static void scan_payload_environment(PayloadEnvInfo *env, bool stop_prior_self) {
    if (!env) {
        return;
    }
    memset(env, 0, sizeof(*env));

    /* Read-only kstuff-ng-p2k v1.06.3 resume gate check (never executes raw kekcall syscall). */
    kernel_event_flag_t kstuff_ef = -1;
    if (sceKernelOpenEventFlag(&kstuff_ef, KSTUFF_RESUME_EVENT_NAME) >= 0) {
        env->kstuff = true;
        env->kstuff_resume_gate = true;
        sceKernelCloseEventFlag(kstuff_ef);
    }

    int mib[4] = { 1, 14, 8, 0 }; /* CTL_KERN, KERN_PROC, KERN_PROC_PROC, 0 */
    size_t len = 0;
    if (sysctl(mib, 4, NULL, &len, NULL, 0) < 0 || len == 0 || len > (2u * 1024u * 1024u)) {
        return;
    }
    uint8_t *buf = (uint8_t *)malloc(len);
    if (!buf) {
        return;
    }
    if (sysctl(mib, 4, buf, &len, NULL, 0) == 0) {
        pid_t self = getpid();
        const size_t min_size = offsetof(struct kinfo_proc, ki_comm) + COMMLEN + 1;
        size_t off = 0;
        while (off + min_size <= len) {
            int ki_structsize = 0;
            memcpy(&ki_structsize, buf + off, sizeof(ki_structsize));
            if (ki_structsize < (int)min_size || off + (size_t)ki_structsize > len) {
                break;
            }
            pid_t ki_pid = 0;
            memcpy(&ki_pid, buf + off + offsetof(struct kinfo_proc, ki_pid), sizeof(ki_pid));
            char ki_tdname[TDNAMLEN + 1];
            char ki_comm[COMMLEN + 1];
            memcpy(ki_tdname, buf + off + offsetof(struct kinfo_proc, ki_tdname), TDNAMLEN);
            ki_tdname[TDNAMLEN] = '\0';
            memcpy(ki_comm, buf + off + offsetof(struct kinfo_proc, ki_comm), COMMLEN);
            ki_comm[COMMLEN] = '\0';
            if (ki_pid > 0 && ki_pid != self) {
                classify_payload_name(ki_comm, env);
                classify_payload_name(ki_tdname, env);

                if (stop_prior_self) {
                    bool name_match =
                        (strncmp(ki_comm, DAEMON_PROC_NAME, sizeof(DAEMON_PROC_NAME) - 1) == 0) ||
                        (strncmp(ki_tdname, DAEMON_PROC_NAME, sizeof(DAEMON_PROC_NAME) - 1) == 0);
                    if (name_match) {
                        klog_printf("ps5_toastd: stopping prior instance pid=%d (fw=%s)\n", (int)ki_pid, g_fw_str);
                        kill(ki_pid, SIGTERM);
                        for (int i = 0; i < 15; i++) {
                            usleep(200000);
                            if (kill(ki_pid, 0) != 0 && errno == ESRCH) {
                                break;
                            }
                            if (i == 7) {
                                kill(ki_pid, SIGKILL);
                            }
                        }
                    }
                }
            }
            off += (size_t)ki_structsize;
        }
    }
    free(buf);
}

static void detach_stdio(void) {
    int dn = open("/dev/null", O_RDWR);
    if (dn >= 0) {
        dup2(dn, STDIN_FILENO);
        dup2(dn, STDOUT_FILENO);
        dup2(dn, STDERR_FILENO);
        if (dn > STDERR_FILENO) {
            close(dn);
        }
    } else {
        close(STDIN_FILENO);
        close(STDOUT_FILENO);
        close(STDERR_FILENO);
    }
}

static int show_orbis_toast(const char *title, const char *sub, const char *icon) {
    memset(&g_notif_req, 0, sizeof(g_notif_req));
    g_notif_req.target_id = -1;

    int written;
    if (sub && sub[0]) {
        written = snprintf(g_notif_req.message, sizeof(g_notif_req.message), "%s\n%s", title, sub);
    } else {
        written = snprintf(g_notif_req.message, sizeof(g_notif_req.message), "%s", title);
    }
    size_t msg_len = (written < 0) ? 0 : ((size_t)written >= sizeof(g_notif_req.message) ? sizeof(g_notif_req.message) - 1 : (size_t)written);
    utf8_trim_incomplete(g_notif_req.message, msg_len);

    if (icon && is_safe_icon_uri(icon)) {
        g_notif_req.use_icon_image_uri = 1;
        snprintf(g_notif_req.uri, sizeof(g_notif_req.uri), "%s", icon);
    }

    int ret = sceKernelSendNotificationRequest(0, &g_notif_req, sizeof(g_notif_req), 0);
    if (ret != 0) {
        klog_printf("ps5_toastd: sceKernelSendNotificationRequest failed ret=0x%08x (fw=%s)\n",
                    (unsigned int)ret, g_fw_str);
    }
    return ret;
}

static long elapsed_ms(const struct timespec *start, const struct timespec *now) {
    return (now->tv_sec - start->tv_sec) * 1000L + (now->tv_nsec - start->tv_nsec) / 1000000L;
}

static void apply_socket_timeout(int fd, int optname, long ms) {
    if (ms < 50) ms = 50;
    struct timeval tv;
    tv.tv_sec = ms / 1000L;
    tv.tv_usec = (ms % 1000L) * 1000L;
    setsockopt(fd, SOL_SOCKET, optname, &tv, sizeof(tv));
}

/* Return values for read_line_framed:
 *   >0 : complete NUL-terminated single line (stripped at first \n / \r\n)
 *    0 : empty / EOF with no data
 *   -1 : timeout or incomplete frame (no \n)
 *   -2 : embedded NUL byte
 *   -3 : line exceeded MAX_LINE_BYTES - 1
 */
static int read_line_framed(int fd, char *buf, size_t cap) {
    struct timespec start, now;
    clock_gettime(CLOCK_MONOTONIC, &start);
    const long total_budget_ms = IO_TIMEOUT_SEC * 1000L;

    size_t total = 0;
    while (total + 1 < cap) {
        clock_gettime(CLOCK_MONOTONIC, &now);
        long rem = total_budget_ms - elapsed_ms(&start, &now);
        if (rem <= 0) {
            return -1;
        }
        apply_socket_timeout(fd, SO_RCVTIMEO, rem);

        ssize_t n;
        do {
            n = read(fd, buf + total, cap - 1 - total);
        } while (n < 0 && errno == EINTR);

        if (n < 0) {
            return -1;
        }
        if (n == 0) {
            return (total == 0) ? 0 : -1;
        }

        /* Reject embedded NUL bytes */
        if (memchr(buf + total, '\0', (size_t)n) != NULL) {
            return -2;
        }

        /* Terminate strictly at the first newline so pipelined lines cannot bleed */
        char *nl = (char *)memchr(buf + total, '\n', (size_t)n);
        if (nl != NULL) {
            size_t line_len = (size_t)(nl - buf);
            if (line_len > 0 && buf[line_len - 1] == '\r') {
                line_len--;
            }
            buf[line_len] = '\0';
            return (int)line_len;
        }
        total += (size_t)n;
    }
    return -3;
}

static void write_all(int fd, const char *msg) {
    size_t len = strlen(msg);
    size_t sent = 0;
#ifdef MSG_NOSIGNAL
    int flags = MSG_NOSIGNAL;
#else
    int flags = 0;
#endif
    while (sent < len) {
        ssize_t n;
        do {
            n = send(fd, msg + sent, len - sent, flags);
        } while (n < 0 && errno == EINTR);
        if (n <= 0) {
            break;
        }
        sent += (size_t)n;
    }
}

static void write_all_fd(int fd, const char *msg) {
    size_t len = strlen(msg);
    size_t sent = 0;
    while (sent < len) {
        ssize_t n;
        do {
            n = write(fd, msg + sent, len - sent);
        } while (n < 0 && errno == EINTR);
        if (n <= 0) {
            break;
        }
        sent += (size_t)n;
    }
}

static int bind_listener(int port) {
    int srv = socket(AF_INET, SOCK_STREAM, 0);
    if (srv < 0) {
        int saved_errno = errno;
        klog_printf("ps5_toastd: socket() failed errno=%d (fw=%s)\n", saved_errno, g_fw_str);
        errno = saved_errno;
        return -1;
    }

    int one = 1;
    setsockopt(srv, SOL_SOCKET, SO_REUSEADDR, &one, sizeof(one));
#ifdef SO_NOSIGPIPE
    setsockopt(srv, SOL_SOCKET, SO_NOSIGPIPE, &one, sizeof(one));
#endif

    struct sockaddr_in addr;
    memset(&addr, 0, sizeof(addr));
    addr.sin_family = AF_INET;
    addr.sin_port = htons((uint16_t)port);
    addr.sin_addr.s_addr = htonl(INADDR_ANY);

    if (bind(srv, (struct sockaddr *)&addr, sizeof(addr)) < 0) {
        int saved_errno = errno;
        klog_printf("ps5_toastd: bind(:%d) failed errno=%d (fw=%s)\n", port, saved_errno, g_fw_str);
        close(srv);
        errno = saved_errno;
        return -1;
    }
    if (listen(srv, 8) < 0) {
        int saved_errno = errno;
        klog_printf("ps5_toastd: listen(:%d) failed errno=%d (fw=%s)\n", port, saved_errno, g_fw_str);
        close(srv);
        errno = saved_errno;
        return -1;
    }
    return srv;
}

static bool handle_client(int cli, int port) {
    int one = 1;
#ifdef SO_NOSIGPIPE
    setsockopt(cli, SOL_SOCKET, SO_NOSIGPIPE, &one, sizeof(one));
#endif
    setsockopt(cli, IPPROTO_TCP, TCP_NODELAY, &one, sizeof(one));
    apply_socket_timeout(cli, SO_RCVTIMEO, IO_TIMEOUT_SEC * 1000L);
    apply_socket_timeout(cli, SO_SNDTIMEO, IO_TIMEOUT_SEC * 1000L);

    int line_len = read_line_framed(cli, g_line_buf, sizeof(g_line_buf));
    if (line_len == 0) {
        return false;
    }
    if (line_len == -1) {
        write_all(cli, "{\"ok\":false,\"err\":\"invalid_or_incomplete_frame\"}\n");
        return false;
    }
    if (line_len == -2) {
        write_all(cli, "{\"ok\":false,\"err\":\"embedded_nul_byte\"}\n");
        return false;
    }
    if (line_len == -3) {
        write_all(cli, "{\"ok\":false,\"err\":\"frame_too_large\"}\n");
        return false;
    }

    char cmd[32];
    json_get_str(g_line_buf, "cmd", cmd, sizeof(cmd));

    if (strcmp(cmd, "ping") == 0) {
        bool has_notif_send = (resolve_sce_notification_send() != NULL);
        PayloadEnvInfo env;
        scan_payload_environment(&env, false);
        char companions[256];
        char conflicts[128];
        format_companions_json(&env, companions, sizeof(companions));
        format_conflicts_json(&env, g_fw_raw, conflicts, sizeof(conflicts));
        snprintf(
            g_resp_buf, sizeof(g_resp_buf),
            "{\"ok\":true,\"daemon\":\"" DAEMON_NAME "\",\"version\":\"" DAEMON_VERSION
            "\",\"port\":%d,\"fw\":\"%s\",\"pid\":%d,"
            "\"restMode\":\"%s\",\"resumes\":%u,"
            "\"kstuff\":%s,\"kstuffResumeGate\":%s,\"shadowmount\":%s,"
            "\"companions\":%s,\"conflicts\":%s,"
            "\"capabilities\":[\"orbis_icon\",%s\"shutdown\"]}\n",
            port,
            g_fw_str,
            (int)getpid(),
            g_has_sys_state_ef ? "event_flag+sigcont" : "sigcont",
            (unsigned int)g_resume_count,
            env.kstuff ? "true" : "false",
            env.kstuff_resume_gate ? "true" : "false",
            env.shadowmount ? "true" : "false",
            companions,
            conflicts,
            has_notif_send ? "\"interactive_toast\",\"native_trophy\",\"native_templates\"," : "");
        write_all(cli, g_resp_buf);
        return false;
    } else if (strcmp(cmd, "shutdown") == 0) {
        write_all(cli, "{\"ok\":true,\"status\":\"stopping\"}\n");
        g_running = 0;
        return false;
    } else if (strcmp(cmd, "native") == 0) {
        char tmpl[40], title[256], sub[256], extra[256], icon[64], channel[48], sound[48], device[24], battery[24];
        json_get_str(g_line_buf, "template", tmpl, sizeof(tmpl));
        json_get_str(g_line_buf, "message", title, sizeof(title));
        json_get_str(g_line_buf, "subMessage", sub, sizeof(sub));
        json_get_str(g_line_buf, "extraMessage", extra, sizeof(extra));
        json_get_str(g_line_buf, "icon", icon, sizeof(icon));
        json_get_str(g_line_buf, "channelType", channel, sizeof(channel));
        json_get_str(g_line_buf, "soundEffect", sound, sizeof(sound));
        json_get_str(g_line_buf, "device", device, sizeof(device));
        json_get_str(g_line_buf, "battery", battery, sizeof(battery));
        int val_pct = json_get_int(g_line_buf, "value", 50);
        int user_id = json_get_int(g_line_buf, "userId", SCE_NOTIFICATION_LOCAL_USER_ID_SYSTEM);
        bool is_logged = json_get_bool(g_line_buf, "isLogged", true);

        struct timespec now;
        clock_gettime(CLOCK_REALTIME, &now);
        uint32_t nid = next_numeric_notification_id();

        int tlen = build_native_template(
            g_tmpl_buf, sizeof(g_tmpl_buf),
            tmpl, title, sub, extra, icon, channel, sound,
            val_pct, device, battery, nid, now.tv_sec, now.tv_nsec);

        if (tlen == -2) {
            write_all(cli, "{\"ok\":false,\"err\":\"unknown_template\"}\n");
            return false;
        }
        if (tlen < 0) {
            write_all(cli, "{\"ok\":false,\"err\":\"template_overflow\"}\n");
            return false;
        }

        sce_notif_send_fn send_fn = resolve_sce_notification_send();
        if (!send_fn) {
            show_orbis_toast(title[0] ? title : tmpl, sub, "cxml://psnotification/tex_icon_system");
            write_all(cli, "{\"ok\":true,\"mode\":\"orbis_fallback\",\"err\":\"libSceNotification unavailable\"}\n");
            return true;
        }

        int ret = send_fn(user_id, is_logged, g_tmpl_buf);
        if (ret != 0) {
            klog_printf("ps5_toastd: sceNotificationSend(native/%s, uid=0x%x) failed ret=0x%08x (fw=%s)\n",
                        tmpl, (unsigned int)user_id, (unsigned int)ret, g_fw_str);
        }
        snprintf(g_resp_buf, sizeof(g_resp_buf),
                 "{\"ok\":%s,\"mode\":\"native\",\"template\":\"%s\",\"id\":\"%u\",\"ret\":%d}\n",
                 (ret == 0) ? "true" : "false", tmpl, nid, ret);
        write_all(cli, g_resp_buf);
        return true;
    } else if (strcmp(cmd, "trophy") == 0) {
        char title[256], sub[256], grade_raw[32], icon_url[256];
        json_get_str(g_line_buf, "message", title, sizeof(title));
        json_get_str(g_line_buf, "subMessage", sub, sizeof(sub));
        json_get_str(g_line_buf, "grade", grade_raw, sizeof(grade_raw));
        json_get_str(g_line_buf, "iconUrl", icon_url, sizeof(icon_url));
        int progress = json_get_int(g_line_buf, "progress", 100);
        int user_id = json_get_int(g_line_buf, "userId", SCE_NOTIFICATION_LOCAL_USER_ID_SYSTEM);
        bool is_logged = json_get_bool(g_line_buf, "isLogged", true);

        if (!title[0]) {
            write_all(cli, "{\"ok\":false,\"err\":\"missing_message\"}\n");
            return false;
        }

        ensure_trophy_grade_icons();

        struct timespec now;
        clock_gettime(CLOCK_REALTIME, &now);
        uint32_t nid = next_numeric_notification_id();
        const char *norm_grade = "bronze";

        int tlen = build_trophy_template(
            g_tmpl_buf, sizeof(g_tmpl_buf),
            title, sub, grade_raw, progress, icon_url, g_trophy_icon_dir,
            nid, now.tv_sec, now.tv_nsec, &norm_grade);

        if (tlen == -2) {
            write_all(cli, "{\"ok\":false,\"err\":\"invalid_icon_uri\"}\n");
            return false;
        }
        if (tlen < 0) {
            write_all(cli, "{\"ok\":false,\"err\":\"template_overflow\"}\n");
            return false;
        }

        sce_notif_send_fn send_fn = resolve_sce_notification_send();
        if (!send_fn) {
            show_orbis_toast(title, sub, "cxml://psnotification/tex_default_icon_trophy");
            write_all(cli, "{\"ok\":true,\"mode\":\"orbis_fallback\",\"err\":\"libSceNotification unavailable\"}\n");
            return true;
        }

        int ret = send_fn(user_id, is_logged, g_tmpl_buf);
        if (ret != 0) {
            klog_printf("ps5_toastd: sceNotificationSend(trophy/%s, uid=0x%x) failed ret=0x%08x (fw=%s)\n",
                        norm_grade, (unsigned int)user_id, (unsigned int)ret, g_fw_str);
        }
        snprintf(g_resp_buf, sizeof(g_resp_buf),
                 "{\"ok\":%s,\"mode\":\"native_trophy\",\"grade\":\"%s\",\"iconDir\":\"%s\",\"id\":\"%u\",\"ret\":%d}\n",
                 (ret == 0) ? "true" : "false", norm_grade, g_trophy_icon_dir, nid, ret);
        write_all(cli, g_resp_buf);
        return true;
    } else if (strcmp(cmd, "interactive") == 0) {
        char title[256], sub[512], icon[256], icon_type[32], action_name[128], action_url[256], channel[48];
        json_get_str(g_line_buf, "message", title, sizeof(title));
        json_get_str(g_line_buf, "subMessage", sub, sizeof(sub));
        json_get_str(g_line_buf, "icon", icon, sizeof(icon));
        json_get_str(g_line_buf, "iconType", icon_type, sizeof(icon_type));
        json_get_str(g_line_buf, "actionName", action_name, sizeof(action_name));
        json_get_str(g_line_buf, "actionUrl", action_url, sizeof(action_url));
        json_get_str(g_line_buf, "channelType", channel, sizeof(channel));
        int user_id = json_get_int(g_line_buf, "userId", SCE_NOTIFICATION_LOCAL_USER_ID_SYSTEM);
        bool is_logged = json_get_bool(g_line_buf, "isLogged", true);

        if (!title[0]) {
            write_all(cli, "{\"ok\":false,\"err\":\"missing_message\"}\n");
            return false;
        }

        struct timespec now;
        clock_gettime(CLOCK_REALTIME, &now);
        uint32_t nid = next_numeric_notification_id();

        int tlen = build_interactive_template(
            g_tmpl_buf, sizeof(g_tmpl_buf),
            title, sub, icon, icon_type,
            action_name, action_url, channel,
            nid, now.tv_sec, now.tv_nsec);

        if (tlen == -2) {
            write_all(cli, "{\"ok\":false,\"err\":\"invalid_icon_uri\"}\n");
            return false;
        }
        if (tlen < 0) {
            write_all(cli, "{\"ok\":false,\"err\":\"template_overflow\"}\n");
            return false;
        }

        sce_notif_send_fn send_fn = resolve_sce_notification_send();
        if (!send_fn) {
            show_orbis_toast(title, sub, "cxml://psnotification/tex_icon_system");
            write_all(cli, "{\"ok\":true,\"mode\":\"orbis_fallback\",\"err\":\"libSceNotification unavailable\"}\n");
            return true;
        }

        int ret = send_fn(user_id, is_logged, g_tmpl_buf);
        if (ret != 0) {
            klog_printf("ps5_toastd: sceNotificationSend(interactive, uid=0x%x) failed ret=0x%08x (fw=%s)\n",
                        (unsigned int)user_id, (unsigned int)ret, g_fw_str);
        }
        snprintf(g_resp_buf, sizeof(g_resp_buf),
                 "{\"ok\":%s,\"mode\":\"interactive\",\"id\":\"%u\",\"ret\":%d}\n",
                 (ret == 0) ? "true" : "false", nid, ret);
        write_all(cli, g_resp_buf);
        return true;
    } else {
        /* Default / "toast": OrbisNotificationRequest (0xC30 bytes, full native icons) */
        char title[512], sub[512], icon[512];
        json_get_str(g_line_buf, "message", title, sizeof(title));
        json_get_str(g_line_buf, "subMessage", sub, sizeof(sub));
        json_get_str(g_line_buf, "icon", icon, sizeof(icon));

        if (!title[0]) {
            write_all(cli, "{\"ok\":false,\"err\":\"missing_message\"}\n");
            return false;
        }

        bool icon_ok = is_safe_icon_uri(icon);
        int ret = show_orbis_toast(title, sub, icon_ok ? icon : "");
        snprintf(g_resp_buf, sizeof(g_resp_buf),
                 "{\"ok\":%s,\"mode\":\"orbis\",\"icon\":%s,\"ret\":%d}\n",
                 (ret == 0) ? "true" : "false",
                 icon_ok ? "true" : "false",
                 ret);
        write_all(cli, g_resp_buf);
        return true;
    }
}

int main(int argc, char **argv) {
    int port = DEFAULT_PORT;
    if (argc >= 2 && argv[1] && argv[1][0]) {
        char *end = NULL;
        errno = 0;
        long parsed = strtol(argv[1], &end, 10);
        if (errno == 0 && end != argv[1] && *end == '\0' && parsed >= 1 && parsed <= 65535) {
            port = (int)parsed;
        }
    }

    signal(SIGPIPE, SIG_IGN);
    signal(SIGCHLD, SIG_IGN);
    signal(SIGHUP, SIG_IGN);
    struct sigaction sa;
    memset(&sa, 0, sizeof(sa));
    sa.sa_handler = handle_stop_signal;
    sigemptyset(&sa.sa_mask);
    sa.sa_flags = 0;
    sigaction(SIGTERM, &sa, NULL);
    sigaction(SIGINT, &sa, NULL);
    sa.sa_handler = handle_sigcont;
    sigaction(SIGCONT, &sa, NULL);

    chdir("/");
    syscall(SYS_setsid);
    (void)sceKernelSetProcessName(DAEMON_PROC_NAME);
    syscall(SYS_thr_set_name, -1, DAEMON_PROC_NAME);

    g_fw_raw = kernel_get_fw_version();
    format_ps5_fw_version(g_fw_raw, g_fw_str, sizeof(g_fw_str));

    int lb = probe_loopback_port(port);
    PayloadEnvInfo env;
    scan_payload_environment(&env, true);
    if (lb == LOOPBACK_PORT_FOREIGN_CONFLICT) {
        env.port_conflict = true;
    }

    kernel_event_flag_t sys_ef = -1;
    unsigned int sys_state = 0;
    bool announced = false;
    bool rebinding_after_resume = false;
    int bind_retries = 0;
    while (g_running) {
        int srv = bind_listener(port);
        if (srv < 0) {
            if (!announced) {
                if (lb == LOOPBACK_PORT_FOREIGN_CONFLICT && errno == EADDRINUSE) {
                    char err_ack[160];
                    snprintf(err_ack, sizeof(err_ack),
                             "{\"ok\":false,\"err\":\"bind_failed_port_conflict\",\"port\":%d,\"fw\":\"%s\"}\n",
                             port, g_fw_str);
                    write_all_fd(STDOUT_FILENO, err_ack);
                    detach_stdio();
                    klog_printf("ps5_toastd: foreign listener holds :%d (fw=%s); exiting cleanly\n",
                                port, g_fw_str);
                    return -2;
                }
                if (errno == EADDRINUSE && bind_retries < 10) {
                    bind_retries++;
                    usleep(150000);
                    continue;
                }
                char err_ack[128];
                snprintf(err_ack, sizeof(err_ack), "{\"ok\":false,\"err\":\"bind_failed\",\"port\":%d}\n", port);
                write_all_fd(STDOUT_FILENO, err_ack);
                detach_stdio();
                return -2;
            }
            interruptible_sleep_ms(ACCEPT_REBIND_SLEEP_SEC * 1000);
            continue;
        }
        bind_retries = 0;

        bool awake = true;
        if (poll_ps5_system_state(&sys_ef, &sys_state)) {
            awake = ps5_power_state_is_awake(sys_state);
        }

        if (!announced) {
            announced = true;
            char companions[256];
            char conflicts[128];
            format_companions_json(&env, companions, sizeof(companions));
            format_conflicts_json(&env, g_fw_raw, conflicts, sizeof(conflicts));

            char ready[160];
            snprintf(ready, sizeof(ready),
                     "{\"ok\":true,\"daemon\":\"" DAEMON_NAME "\",\"version\":\"" DAEMON_VERSION
                     "\",\"port\":%d,\"fw\":\"%s\"}\n",
                     port, g_fw_str);
            write_all_fd(STDOUT_FILENO, ready);
            detach_stdio();
            klog_printf("ps5_toastd: v" DAEMON_VERSION
                        " listening on :%d (fw=%s [0x%08x], pid=%d, restMode=%s, companions=%s, conflicts=%s)\n",
                        port, g_fw_str, (unsigned int)g_fw_raw, (int)getpid(),
                        g_has_sys_state_ef ? "event_flag+sigcont" : "sigcont",
                        companions, conflicts);

            if (awake) {
                char start_sub[96];
                if (g_fw_raw != 0) {
                    snprintf(start_sub, sizeof(start_sub), "TCP :%d - FW %s", port, g_fw_str);
                } else {
                    snprintf(start_sub, sizeof(start_sub), "TCP :%d - Native Icons + Interactive", port);
                }
                show_orbis_toast(DAEMON_NAME " v" DAEMON_VERSION " ready", start_sub, "cxml://psnotification/tex_icon_system");
                usleep(SONY_API_POST_SLEEP_US);
            }
        } else if (rebinding_after_resume) {
            rebinding_after_resume = false;
            klog_printf("ps5_toastd: rebound :%d after Rest Mode resume #%u (fw=%s, kstuff=%d, gate=%d, smp=%d)\n",
                        port, (unsigned int)g_resume_count, g_fw_str,
                        env.kstuff ? 1 : 0, env.kstuff_resume_gate ? 1 : 0, env.shadowmount ? 1 : 0);
        }

        struct timespec last_tick;
        clock_gettime(CLOCK_MONOTONIC, &last_tick);
        int consecutive_errors = 0;
        while (g_running) {
            if (poll_ps5_system_state(&sys_ef, &sys_state) && !ps5_power_state_is_awake(sys_state)) {
                /* Entering Rest Mode (e.g. SUSPEND_ON_GOING): release listener socket before S3 suspend. */
                close(srv);
                srv = -1;
                while (g_running) {
                    interruptible_sleep_ms(250);
                    if (!g_running) {
                        break;
                    }
                    if (g_resumed) {
                        break;
                    }
                    if (poll_ps5_system_state(&sys_ef, &sys_state) && sys_state == SYSTEM_STATE_WORKING) {
                        break;
                    }
                }
                if (g_running) {
                    g_resumed = 0;
                    g_resume_count++;
                    wait_for_resume_settle();
                    scan_payload_environment(&env, false);
                    rebinding_after_resume = true;
                }
                break;
            }

            struct timespec now;
            clock_gettime(CLOCK_MONOTONIC, &now);
            if (g_resumed || (now.tv_sec - last_tick.tv_sec) >= MONOTONIC_SLEEP_JUMP_SEC) {
                g_resumed = 0;
                g_resume_count++;
                wait_for_resume_settle();
                scan_payload_environment(&env, false);
                rebinding_after_resume = true;
                break;
            }
            last_tick = now;

            struct pollfd pfd;
            pfd.fd = srv;
            pfd.events = POLLIN;
            pfd.revents = 0;
            int prc = poll(&pfd, 1, ACCEPT_POLL_MS);
            if (prc < 0) {
                if (!g_running) {
                    break;
                }
                if (errno == EINTR) {
                    continue;
                }
                consecutive_errors++;
                klog_printf("ps5_toastd: poll() error errno=%d (%d)\n", errno, consecutive_errors);
                if (consecutive_errors >= 5) {
                    break;
                }
                usleep(100000);
                continue;
            }
            if (prc == 0) {
                consecutive_errors = 0;
                continue;
            }
            if (pfd.revents & (POLLERR | POLLHUP | POLLNVAL)) {
                consecutive_errors++;
                klog_printf("ps5_toastd: listener poll revents=0x%x (%d)\n", (unsigned int)pfd.revents, consecutive_errors);
                if (consecutive_errors >= 5) {
                    break;
                }
                usleep(100000);
                continue;
            }
            if (!(pfd.revents & POLLIN)) {
                continue;
            }

            struct sockaddr_in peer;
            socklen_t peer_len = sizeof(peer);
            memset(&peer, 0, sizeof(peer));
            int cli = accept(srv, (struct sockaddr *)&peer, &peer_len);
            if (cli < 0) {
                if (!g_running) {
                    break;
                }
                if (errno == EINTR || errno == EAGAIN || errno == EWOULDBLOCK || errno == ECONNABORTED) {
                    consecutive_errors = 0;
                    continue;
                }
                consecutive_errors++;
                klog_printf("ps5_toastd: accept() error errno=%d (%d)\n", errno, consecutive_errors);
                if (consecutive_errors >= 5) {
                    break;
                }
                usleep(100000);
                continue;
            }

            if (peer_len < (socklen_t)sizeof(peer) ||
                peer.sin_family != AF_INET ||
                !is_home_network_ipv4(ntohl(peer.sin_addr.s_addr))) {
                char peer_ip[INET_ADDRSTRLEN] = "unknown";
                if (peer.sin_family == AF_INET) {
                    inet_ntop(AF_INET, &peer.sin_addr, peer_ip, sizeof(peer_ip));
                }
                klog_printf("ps5_toastd: rejected non-home-network peer %s\n", peer_ip);
                close(cli);
                continue;
            }

            consecutive_errors = 0;
            bool pace = handle_client(cli, port);
            close(cli);
            if (pace && g_running) {
                usleep(SONY_API_POST_SLEEP_US);
            }
            /* Refresh monotonic baseline after client handling + pacing so slow clients never trip Rest Mode rebind. */
            clock_gettime(CLOCK_MONOTONIC, &last_tick);
        }

        if (srv >= 0) {
            close(srv);
        }
        if (g_running && !rebinding_after_resume) {
            interruptible_sleep_ms(ACCEPT_REBIND_SLEEP_SEC * 1000);
        }
    }

    if (sys_ef >= 0) {
        sceKernelCloseEventFlag(sys_ef);
    }
    klog_printf("ps5_toastd: exited cleanly\n");
    return 0;
}

#else

/* ── Host-side Unit Tests (JSON, Surrogates, UTF-8, Security, Templates) ── */
int main(void) {
    char out[512];

    /* 1. Basic escapes & unicode BMP */
    const char *sample =
        "{\"cmd\":\"interactive\",\"message\":\"Hello \\\"PS5\\\"\\nLine2\","
        "\"subMessage\":\"Score: \\u2605 100%\",\"isLogged\":false,"
        "\"actionName\":\"Open Debug\",\"actionUrl\":\"pssettings:play?function=debug_settings\",\"icon\":\"download\"}";

    if (!json_get_str(sample, "cmd", out, sizeof(out)) || strcmp(out, "interactive") != 0) return 1;
    if (!json_get_str(sample, "message", out, sizeof(out)) || strcmp(out, "Hello \"PS5\"\nLine2") != 0) return 2;
    if (!json_get_str(sample, "subMessage", out, sizeof(out)) || strstr(out, "\xe2\x98\x85") == NULL) return 3;
    if (json_get_bool(sample, "isLogged", true) != false) return 4;

    /* 2. Nested object key hijack MUST fail */
    const char *nested_hijack = "{\"meta\":{\"cmd\":\"shutdown\",\"message\":123},\"message\":\"real_msg\",\"icon\":\"cxml://psnotification/tex_default_icon_trophy\"}";
    if (json_get_str(nested_hijack, "cmd", out, sizeof(out))) return 5;
    if (!json_get_str(nested_hijack, "message", out, sizeof(out)) || strcmp(out, "real_msg") != 0) return 6;

    /* 3. UTF-16 surrogate pair emoji (\uD83C\uDFC6 = U+1F3C6 = F0 9F 8F 86) */
    const char *emoji = "{\"message\":\"Win \\uD83C\\uDFC6!\",\"subMessage\":\"Bad \\uD83C lone\"}";
    if (!json_get_str(emoji, "message", out, sizeof(out)) || strcmp(out, "Win \xf0\x9f\x8f\x86!") != 0) return 7;
    if (!json_get_str(emoji, "subMessage", out, sizeof(out)) || strcmp(out, "Bad  lone") != 0) return 8;

    /* 4. UTF-8 boundary truncation */
    char tiny[7];
    json_get_str("{\"m\":\"abcd\\u2605z\"}", "m", tiny, sizeof(tiny));
    if (strcmp(tiny, "abcd") != 0) return 9; /* 4 ASCII + 3-byte star won't fit in 6 bytes -> must trim star cleanly */

    /* 5. URI & traversal guards */
    if (!is_safe_icon_uri("cxml://psnotification/tex_default_icon_trophy")) return 10;
    if (!is_safe_icon_uri("CXML://psnotification/tex_icon_system")) return 11;
    if (is_safe_icon_uri("cxml://psnotification/../../etc/passwd")) return 12;
    if (is_safe_icon_uri("file:///data/../../system/priv/foo.png")) return 13;
    if (is_safe_icon_uri("file:///data/%2e%2e/foo.png")) return 14;
    if (!is_safe_icon_uri("file:///data/ps5toast/icon.png")) return 15;
    if (is_safe_icon_uri("javascript:alert(1)")) return 16;
    if (is_safe_action_url("pssettings:")) return 17;
    if (is_safe_action_url("javascript:evil()")) return 18;
    if (!is_safe_action_url("PSSETTINGS:play?function=debug_settings")) return 19;

    /* 6. Interactive URL icon rejection inside template builder */
    if (build_interactive_template(g_tmpl_buf, sizeof(g_tmpl_buf), "Hi", "", "file:///system/secret.png", "Url", "", "", "Downloads", 123456789u, 1700000000, 0) != -2) return 20;

    /* 7. InteractiveToastTemplateB with action + createdDateTime + numeric ID (no updated/expirationDateTime) */
    int len1 = build_interactive_template(
        g_tmpl_buf, sizeof(g_tmpl_buf),
        "Quote \"Test\"\nLine2", "Sub\\Slash", "download", "Predefined",
        "Debug \"Now\"", "pssettings:play?function=debug_settings", "Downloads",
        next_numeric_notification_id(), 1700000000, 123000000);
    if (len1 <= 0 || strstr(g_tmpl_buf, "InteractiveToastTemplateB") == NULL) return 21;
    if (strstr(g_tmpl_buf, "\"createdDateTime\"") == NULL || strstr(g_tmpl_buf, "\"localNotificationId\"") == NULL) return 22;
    if (strstr(g_tmpl_buf, "updatedDateTime") != NULL || strstr(g_tmpl_buf, "expirationDateTime") != NULL) return 22;
    if (strstr(g_tmpl_buf, "Quote \\\"Test\\\"\\nLine2") == NULL) return 23;

    /* 8. ToastTemplateB without action */
    int len2 = build_interactive_template(
        g_tmpl_buf, sizeof(g_tmpl_buf),
        "Plain Interactive", "No button", "download", "Predefined",
        "", "", "InvalidChannel",
        next_numeric_notification_id(), 1700000000, 0);
    if (len2 <= 0 || strstr(g_tmpl_buf, "\"viewTemplateType\":\"ToastTemplateB\"") == NULL) return 24;
    if (strstr(g_tmpl_buf, "\"channelType\":\"Downloads\"") == NULL) return 25;
    if (strstr(g_tmpl_buf, "updatedDateTime") != NULL || strstr(g_tmpl_buf, "expirationDateTime") != NULL) return 25;

    /* 9. json_get_int & InteractiveToastTrophy (all 4 grades + unsafe URI guard) */
    if (json_get_int("{\"progress\":73,\"nested\":{\"progress\":1}}", "progress", -1) != 73) return 26;
    if (json_get_int("{\"nested\":{\"progress\":1}}", "progress", 99) != 99) return 27;

    const char *og = NULL;
    int tlen_p = build_trophy_template(
        g_tmpl_buf, sizeof(g_tmpl_buf),
        "Touch Grass", "PS5 Debug Toast", "platinum", 100, "", "/user/data/ps5toast",
        next_numeric_notification_id(), 1700000000, 0, &og);
    if (tlen_p <= 0 || strcmp(og, "platinum") != 0) return 28;
    if (strstr(g_tmpl_buf, "\"viewTemplateType\":\"InteractiveToastTrophy\"") == NULL) return 29;
    if (strstr(g_tmpl_buf, "\"soundEffect\":\"psfx_platinum_trophy_toast\"") == NULL) return 30;
    if (strstr(g_tmpl_buf, "\"gradeIcon\":\"trophy_grade1_platinum\"") == NULL) return 31;
    if (strstr(g_tmpl_buf, "/user/data/ps5toast/trophy_v2_platinum.png") == NULL) return 32;
    if (strstr(g_tmpl_buf, "iconSize") != NULL || strstr(g_tmpl_buf, "pstc:browse") != NULL) return 33;
    if (strstr(g_tmpl_buf, "updatedDateTime") != NULL || strstr(g_tmpl_buf, "expirationDateTime") != NULL) return 33;

    int tlen_g = build_trophy_template(g_tmpl_buf, sizeof(g_tmpl_buf), "Gold Test", "Game", "gold", 65, "", "/user/data/ps5toast", next_numeric_notification_id(), 1700000000, 0, &og);
    if (tlen_g <= 0 || strcmp(og, "gold") != 0 || strstr(g_tmpl_buf, "trophy_grade2_gold") == NULL || strstr(g_tmpl_buf, "psfx_trophy_toast") == NULL || strstr(g_tmpl_buf, "\"progressText\":\"65%\"") == NULL) return 34;

    int tlen_s = build_trophy_template(g_tmpl_buf, sizeof(g_tmpl_buf), "Silver Test", "Game", "silver", 40, "", "", next_numeric_notification_id(), 1700000000, 0, &og);
    if (tlen_s <= 0 || strcmp(og, "silver") != 0 || strstr(g_tmpl_buf, "trophy_grade3_silver") == NULL) return 35;

    int tlen_b = build_trophy_template(g_tmpl_buf, sizeof(g_tmpl_buf), "Bronze Test", "Game", "bronze", 10, "", "/user/data/ps5toast", next_numeric_notification_id(), 1700000000, 0, &og);
    if (tlen_b <= 0 || strcmp(og, "bronze") != 0 || strstr(g_tmpl_buf, "trophy_grade4_bronze") == NULL) return 36;

    if (build_trophy_template(g_tmpl_buf, sizeof(g_tmpl_buf), "Bad", "Game", "gold", 50, "file:///system/secret.png", "", 1u, 1700000000, 0, &og) != -2) return 37;

    /* 10. All 10 native PS5 scenarios (overlay-safe ToastTemplateA/B only; no non-DB indicators or PSN-hydration templates) */
    static const char *const kTmpls[] = {
        "message", "friend_request", "friend_online", "party",
        "volume", "mix", "device", "icon_only", "custom_a", "custom_b"
    };
    static const char *const kForbiddenTemplates[] = {
        "DeviceConnectionIndicator", "VolumeIndicator", "MixSliderIndicator", "IconOnlyToast",
        "InteractiveToastFriendRequest", "InteractiveToastFriendAvailable",
        "InteractiveToastVoiceChat", "InteractiveToastMessages",
        "updatedDateTime", "expirationDateTime"
    };
    for (size_t i = 0; i < sizeof(kTmpls) / sizeof(kTmpls[0]); i++) {
        int nlen = build_native_template(
            g_tmpl_buf, sizeof(g_tmpl_buf), kTmpls[i],
            "Title", "Sub", "Extra", "", "", "default", 75, "game", "low",
            next_numeric_notification_id(), 1700000000, 0);
        if (nlen <= 0) return 40 + (int)i;
        if (strstr(g_tmpl_buf, "\"createdDateTime\"") == NULL || strstr(g_tmpl_buf, "\"localNotificationId\"") == NULL) return 60 + (int)i;
        for (size_t j = 0; j < sizeof(kForbiddenTemplates) / sizeof(kForbiddenTemplates[0]); j++) {
            if (strstr(g_tmpl_buf, kForbiddenTemplates[j]) != NULL) return 80 + (int)i;
        }
    }
    if (build_native_template(g_tmpl_buf, sizeof(g_tmpl_buf), "nope", "T", "S", "", "", "", "", 50, "game", "", 1u, 1700000000, 0) != -2) return 55;

    /* 11. Home-network IPv4 peer allowlist */
    static const uint32_t kAllowedIps[] = {
        0x7F000001u, /* 127.0.0.1 */
        0x0A000005u, /* 10.0.0.5 */
        0xAC100001u, /* 172.16.0.1 */
        0xAC1FFFFEu, /* 172.31.255.254 */
        0xC0A8320Au, /* 192.168.50.10 */
        0xA9FE0C22u  /* 169.254.12.34 */
    };
    static const uint32_t kRejectedIps[] = {
        0x00000000u, /* 0.0.0.0 */
        0x08080808u, /* 8.8.8.8 */
        0x01010101u, /* 1.1.1.1 */
        0xAC0FFFFFu, /* 172.15.255.255 */
        0xAC200001u, /* 172.32.0.1 */
        0xC000020Au, /* 192.0.2.10 (TEST-NET) */
        0xE0000001u  /* 224.0.0.1 (multicast) */
    };
    for (size_t i = 0; i < sizeof(kAllowedIps) / sizeof(kAllowedIps[0]); i++) {
        if (!is_home_network_ipv4(kAllowedIps[i])) return 90 + (int)i;
    }
    for (size_t i = 0; i < sizeof(kRejectedIps) / sizeof(kRejectedIps[0]); i++) {
        if (is_home_network_ipv4(kRejectedIps[i])) return 100 + (int)i;
    }

    /* 12. Firmware version formatter (unknown, Relapse 7.00-13.60, ElNino 14.40-14.42) */
    static const struct {
        uint32_t raw;
        const char *expected;
    } kFwCases[] = {
        { 0x00000000u, "unknown" },
        { 0x07000000u, "7.00" },
        { 0x07610000u, "7.61" },
        { 0x09050000u, "9.05" },
        { 0x10010000u, "10.01" },
        { 0x12700000u, "12.70" },
        { 0x13600000u, "13.60" },
        { 0x14400000u, "14.40" },
        { 0x14420000u, "14.42" }
    };
    char fw_buf[16];
    for (size_t i = 0; i < sizeof(kFwCases) / sizeof(kFwCases[0]); i++) {
        format_ps5_fw_version(kFwCases[i].raw, fw_buf, sizeof(fw_buf));
        if (strcmp(fw_buf, kFwCases[i].expected) != 0) return 110 + (int)i;
    }

    /* 13. Optional userId override parsing (default 0xFE, explicit override, nested hijack ignored) */
    if (json_get_int("{\"cmd\":\"interactive\"}", "userId", SCE_NOTIFICATION_LOCAL_USER_ID_SYSTEM) != 0xFE) return 120;
    if (json_get_int("{\"cmd\":\"interactive\",\"userId\":255}", "userId", SCE_NOTIFICATION_LOCAL_USER_ID_SYSTEM) != 255) return 121;
    if (json_get_int("{\"meta\":{\"userId\":1},\"cmd\":\"interactive\"}", "userId", SCE_NOTIFICATION_LOCAL_USER_ID_SYSTEM) != 0xFE) return 122;

    /* 14. Power-state extraction matching Pharaoh2k/kstuff-ng-p2k v1.06.3 */
    if (ps5_power_state_from_pattern(0x000103E8ULL) != 1000u) return 130;
    if (!ps5_power_state_is_awake(1000u)) return 131;
    if (!ps5_power_state_is_awake(500u)) return 132;
    if (ps5_power_state_is_awake(300u)) return 133;
    if (ps5_power_state_is_awake(0u)) return 134;

    /* 15. Companion & conflict classification */
    PayloadEnvInfo env;
    memset(&env, 0, sizeof(env));
    classify_payload_name("kstuff.elf", &env);
    classify_payload_name("shadowmountplus.elf", &env);
    classify_payload_name("pldmgr.elf", &env);
    classify_payload_name("SceRedisServer", &env);
    classify_payload_name("SceShellCore", &env);
    char comp_buf[256], conf_buf[128];
    format_companions_json(&env, comp_buf, sizeof(comp_buf));
    format_conflicts_json(&env, 0x13600000u, conf_buf, sizeof(conf_buf));
    if (strcmp(comp_buf, "[\"kstuff\",\"shadowmount\",\"pldmgr\"]") != 0) return 135;
    if (strcmp(conf_buf, "[]") != 0) return 136;

    memset(&env, 0, sizeof(env));
    classify_payload_name("customPSNotify", &env);
    format_conflicts_json(&env, 0x13600000u, conf_buf, sizeof(conf_buf));
    if (strcmp(conf_buf, "[\"custompsnotify\"]") != 0) return 137;

    memset(&env, 0, sizeof(env));
    classify_payload_name("etaHEN.elf", &env);
    format_conflicts_json(&env, 0x14400000u, conf_buf, sizeof(conf_buf));
    if (strcmp(conf_buf, "[\"hen_on_elnino\"]") != 0) return 138;

    classify_payload_name("onion_daemon", &env);
    format_conflicts_json(&env, 0x13600000u, conf_buf, sizeof(conf_buf));
    if (strcmp(conf_buf, "[\"multiple_hens\"]") != 0) return 139;

    memset(&env, 0, sizeof(env));
    env.port_conflict = true;
    format_conflicts_json(&env, 0x13600000u, conf_buf, sizeof(conf_buf));
    if (strcmp(conf_buf, "[\"port_conflict\"]") != 0) return 140;

    printf("OK: ps5_toastd host test passed (depth-aware JSON, UTF-16 surrogates, UTF-8 trim, URI/traversal guards, home-network IPv4 filter, fw formatter, userId override, power state, companion/conflict survey, overlay-safe timestamps & templates, InteractiveToastTemplateB=%d B, ToastTemplateB=%d B, InteractiveToastTrophy=%d B, 10 safe native scenarios verified)\n", len1, len2, tlen_p);
    return 0;
}

#endif
