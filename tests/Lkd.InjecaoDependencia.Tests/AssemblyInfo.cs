// As sondas da peça 1 contam instâncias em contadores ESTÁTICOS (por processo). Rodar as classes de teste
// em paralelo faria um teste enxergar instâncias criadas por outro; em série, os deltas são exatos.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
