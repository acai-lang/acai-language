#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>
typedef struct { double number; const char *text; int kind; } AcaiValue;
static AcaiValue acai_num(double n) { return (AcaiValue){n, NULL, 0}; }
static AcaiValue acai_str(const char *s) { return (AcaiValue){0, s ? s : "", 1}; }
static AcaiValue acai_bool(int b) { return (AcaiValue){b ? 1.0 : 0.0, NULL, 2}; }
static const char *acai_text(AcaiValue v) {
    if (v.kind == 1) return v.text ? v.text : "";
    char *buffer = (char *)malloc(64); if (!buffer) return "";
    if (v.kind == 2) snprintf(buffer, 64, "%s", v.number != 0 ? "true" : "false");
    else snprintf(buffer, 64, "%.15g", v.number);
    return buffer;
}
static AcaiValue acai_add(AcaiValue a, AcaiValue b) {
    if (a.kind == 1 || b.kind == 1) {
        const char *x = acai_text(a), *y = acai_text(b);
        size_t n = strlen(x) + strlen(y) + 1; char *s = (char *)malloc(n);
        if (!s) return acai_str(""); snprintf(s, n, "%s%s", x, y); return acai_str(s);
    }
    return acai_num(a.number + b.number);
}
static AcaiValue acai_sub(AcaiValue a, AcaiValue b) { return acai_num(a.number - b.number); }
static AcaiValue acai_mul(AcaiValue a, AcaiValue b) { return acai_num(a.number * b.number); }
static AcaiValue acai_div(AcaiValue a, AcaiValue b) { return acai_num(b.number == 0 ? 0 : a.number / b.number); }
static AcaiValue acai_neg(AcaiValue a) { return acai_num(-a.number); }
static int acai_truth(AcaiValue v) { return v.kind == 1 ? v.text && v.text[0] != '\0' : v.number != 0; }
static AcaiValue acai_eq(AcaiValue a, AcaiValue b, int equal) {
    int same = (a.kind == 1 || b.kind == 1) ? strcmp(acai_text(a), acai_text(b)) == 0 : a.number == b.number;
    return acai_bool(equal ? same : !same);
}
static AcaiValue acai_compare(AcaiValue a, AcaiValue b, const char *op) {
    int result = 0;
    if (a.kind == 1 || b.kind == 1) {
        int c = strcmp(acai_text(a), acai_text(b));
        result = strcmp(op, "<") == 0 ? c < 0 : strcmp(op, "<=") == 0 ? c <= 0 : strcmp(op, ">") == 0 ? c > 0 : c >= 0;
    } else result = strcmp(op, "<") == 0 ? a.number < b.number : strcmp(op, "<=") == 0 ? a.number <= b.number : strcmp(op, ">") == 0 ? a.number > b.number : a.number >= b.number;
    return acai_bool(result);
}
static void acai_show(AcaiValue v) { if (v.kind == 1) puts(v.text ? v.text : ""); else if (v.kind == 2) puts(v.number ? "true" : "false"); else printf("%.15g\n", v.number); }
static AcaiValue acai_input(AcaiValue prompt) {
    acai_show_prompt: ;
    if (prompt.kind == 1) fputs(prompt.text, stdout); else if (prompt.number != 0) fputs(acai_text(prompt), stdout);
    fflush(stdout); char *buffer = (char *)malloc(4096); if (!buffer) return acai_str("");
    if (!fgets(buffer, 4096, stdin)) return acai_str("");
    size_t n = strlen(buffer); if (n && buffer[n - 1] == '\n') buffer[n - 1] = '\0';
    return acai_str(buffer);
}
static int acai_for_continue(AcaiValue current, AcaiValue end, AcaiValue step) {
    return step.number >= 0 ? current.number <= end.number : current.number >= end.number;
}
static AcaiValue acai_normalize_step(AcaiValue step) { return step.number == 0 ? acai_num(1) : step; }
static AcaiValue acai_interpolate(const char *templ, const char **names, AcaiValue *values, const char **pieces, int count, int pieceCount) {
    (void)pieces; (void)pieceCount;
    size_t cap = strlen(templ) + 1; char *out = (char *)malloc(cap); if (!out) return acai_str(""); out[0] = '\0';
    const char *p = templ;
    while (*p) {
        if (*p == '{') {
            const char *end = strchr(p + 1, '}');
            if (end) {
                size_t len = (size_t)(end - p - 1); int found = -1;
                for (int i = 0; i < count; i++) if (strlen(names[i]) == len && strncmp(names[i], p + 1, len) == 0) { found = i; break; }
                if (found >= 0) {
                    const char *text = acai_text(values[found]); size_t add = strlen(text);
                    char *next = (char *)realloc(out, strlen(out) + add + strlen(end + 1) + 1); if (!next) return acai_str(out); out = next; strcat(out, text); p = end + 1; continue;
                }
            }
        }
        size_t used = strlen(out); char *next = (char *)realloc(out, used + 2); if (!next) return acai_str(out); out = next; out[used] = *p++; out[used + 1] = '\0';
    }
    return acai_str(out);
}
int main(void) {
    AcaiValue v_name = acai_num(0);
    AcaiValue v_count = acai_num(0);
    AcaiValue v_index = acai_num(0);
v_name = acai_str("Acai");
v_count = acai_num(3);
acai_show(acai_interpolate("Hello {name}!", (const char*[]){"name"}, (AcaiValue[]){v_name}, (const char*[]){"Hello ","!"}, 1, 2));
acai_show(acai_str("Comment markers in strings stay literal: # /* text */"));
acai_show(acai_add(v_count, acai_num(2)));
if (acai_truth(acai_compare(v_count, acai_num(3), ">="))) {
    acai_show(acai_str("Count is at least three"));
} else {
    acai_show(acai_str("Count is below three"));
}
{
    AcaiValue acai_start_34 = acai_num(1);
    AcaiValue acai_end_34 = acai_num(3);
    AcaiValue acai_step_34 = acai_normalize_step(acai_num(1));
    for (v_index = acai_start_34; acai_for_continue(v_index, acai_end_34, acai_step_34); v_index = acai_add(v_index, acai_step_34)) {
        acai_show(v_index);
    }
}
    return 0;
}
