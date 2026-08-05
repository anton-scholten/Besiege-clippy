/* Runs Besiege's own in-game C# compiler (mcs.dll) offline, via the Mono
   embedding API, so mod compile errors can be found without launching the game.
   Usage: besiegecc <mcs args...> */
#include <dlfcn.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef void  (*set_dirs_t)(const char *, const char *);
typedef void  (*set_asm_path_t)(const char *);
typedef void *(*jit_init_version_t)(const char *, const char *);
typedef void *(*domain_assembly_open_t)(void *, const char *);
typedef void *(*assembly_get_image_t)(void *);
typedef void *(*class_from_name_t)(void *, const char *, const char *);
typedef void *(*class_get_method_from_name_t)(void *, const char *, int);
typedef void *(*runtime_invoke_t)(void *, void *, void **, void **);
typedef void *(*array_new_t)(void *, void *, unsigned long);
typedef char *(*array_addr_with_size_t)(void *, int, unsigned long);
typedef void *(*string_new_t)(void *, const char *);
typedef void *(*get_string_class_t)(void);
typedef void *(*get_corlib_t)(void);
typedef void *(*object_unbox_t)(void *);
typedef char *(*string_to_utf8_t)(void *);

static void *H;
static void *sym(const char *n) {
    void *p = dlsym(H, n);
    if (!p) { fprintf(stderr, "missing symbol %s\n", n); exit(2); }
    return p;
}

int main(int argc, char **argv) {
    const char *libmono = getenv("LIBMONO");
    const char *managed = getenv("MANAGED");
    const char *etcdir  = getenv("MONOETC");
    char mcs[1024];
    snprintf(mcs, sizeof mcs, "%s/mcs.dll", managed);

    H = dlopen(libmono, RTLD_NOW | RTLD_GLOBAL);
    if (!H) { fprintf(stderr, "dlopen: %s\n", dlerror()); return 2; }

    ((set_dirs_t)sym("mono_set_dirs"))(managed, etcdir);
    ((set_asm_path_t)sym("mono_set_assemblies_path"))(managed);

    void *domain = ((jit_init_version_t)sym("mono_jit_init_version"))(mcs, "v2.0.50727");
    if (!domain) { fprintf(stderr, "jit_init failed\n"); return 2; }

    void *asmb = ((domain_assembly_open_t)sym("mono_domain_assembly_open"))(domain, mcs);
    if (!asmb) { fprintf(stderr, "cannot open mcs.dll\n"); return 2; }
    void *image = ((assembly_get_image_t)sym("mono_assembly_get_image"))(asmb);

    void *klass = ((class_from_name_t)sym("mono_class_from_name"))(
        image, "Mono.CSharp", "CompilerCallableEntryPoint");
    if (!klass) { fprintf(stderr, "no CompilerCallableEntryPoint\n"); return 2; }
    void *method = ((class_get_method_from_name_t)sym("mono_class_get_method_from_name"))(
        klass, "InvokeCompiler", 2);
    if (!method) { fprintf(stderr, "no InvokeCompiler(string[],TextWriter)\n"); return 2; }

    /* string[] args */
    array_new_t array_new = (array_new_t)sym("mono_array_new");
    array_addr_with_size_t addr = (array_addr_with_size_t)sym("mono_array_addr_with_size");
    string_new_t string_new = (string_new_t)sym("mono_string_new");
    void *str_class = ((get_string_class_t)sym("mono_get_string_class"))();

    int n = argc - 1;
    void *arr = array_new(domain, str_class, (unsigned long)n);
    for (int i = 0; i < n; i++) {
        void *s = string_new(domain, argv[i + 1]);
        memcpy(addr(arr, (int)sizeof(void *), (unsigned long)i), &s, sizeof(void *));
    }

    /* Console.Error as the TextWriter to receive diagnostics */
    void *corlib = ((get_corlib_t)sym("mono_get_corlib"))();
    void *console = ((class_from_name_t)sym("mono_class_from_name"))(corlib, "System", "Console");
    void *get_error = ((class_get_method_from_name_t)sym("mono_class_get_method_from_name"))(
        console, "get_Error", 0);
    runtime_invoke_t invoke = (runtime_invoke_t)sym("mono_runtime_invoke");
    void *exc = NULL;
    void *writer = invoke(get_error, NULL, NULL, &exc);

    void *params_[2];
    params_[0] = arr;
    params_[1] = writer;
    exc = NULL;
    void *res = invoke(method, NULL, params_, &exc);
    if (exc) { fprintf(stderr, "compiler threw a managed exception\n"); return 3; }

    unsigned char ok = *(unsigned char *)((object_unbox_t)sym("mono_object_unbox"))(res);
    fprintf(stderr, "\n[besiegecc] compile %s\n", ok ? "SUCCEEDED" : "FAILED");
    return ok ? 0 : 1;
}
