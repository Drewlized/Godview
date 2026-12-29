#include <stdatomic.h>
#include <assert.h>
#include <stdio.h>
#include <pthread.h>
typedef struct { int phase; } State;
static const State issued={0}, consumed={1}, revoked={2};
static _Atomic(const State*) owner;
static atomic_int wins;
static int admit(void){ const State *expected=&issued; return atomic_compare_exchange_strong(&owner,&expected,&consumed); }
static void *race(void *unused){(void)unused; if(admit()) atomic_fetch_add(&wins,1); return NULL;}
int main(void){
 atomic_store(&owner,&issued); assert(admit()); assert(!admit());
 atomic_store(&owner,&issued); atomic_store(&owner,&revoked); assert(!admit());
 atomic_store(&owner,&issued); const State *snapshot=atomic_load(&owner); atomic_store(&owner,&revoked); assert(!atomic_compare_exchange_strong(&owner,&snapshot,&consumed));
 for(int i=0;i<1000;i++){pthread_t a,b; atomic_store(&owner,&issued); atomic_store(&wins,0); assert(!pthread_create(&a,NULL,race,NULL)); assert(!pthread_create(&b,NULL,race,NULL)); pthread_join(a,NULL); pthread_join(b,NULL); assert(atomic_load(&wins)==1);}
 puts("PASS: single use, prior revocation, read/CAS revocation, 1000 concurrent pairs (C11 model only)");
}
